using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewCommentsShould : IAsyncLifetime
{
    private CommentFixture fixture = null!;

    private ReviewComments Comments => fixture.Comments;

    private OpenReview Review => fixture.Review;

    public async ValueTask InitializeAsync() => fixture = await CommentFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task StartAThreadWithOneDraft_AnchoredToTheBranchCommit()
    {
        var thread = await fixture.ThreadAsync(40, 42);

        thread.Id.ShouldMatch("^t_[0-9a-f]{10}$");
        thread.File.ShouldBe("src/a.cs");
        thread.Side.ShouldBe("head");
        (thread.StartLine, thread.EndLine).ShouldBe((40, 42));
        thread.Anchor.ShouldBe(new AnchorView(Review.Snapshot.Head, "src/a.cs", 40, 42, "line 40\nline 41\nline 42"));
        var comment = thread.Comments.ShouldHaveSingleItem();
        comment.Id.ShouldMatch("^c_[0-9a-f]{10}$");
        comment.State.ShouldBe("draft");
        comment.Author.ShouldBe(new AuthorView("developer", "You"));
        comment.Body.ShouldBe("Use a guard clause.");
    }

    [Fact]
    public async Task AnchorABaseSideThreadToTheMergeBase()
    {
        var thread = await fixture.ThreadAsync(1, 1, side: "base");

        thread.Anchor.ShouldNotBeNull().Commit.ShouldBe(Review.Snapshot.MergeBase);
        thread.Anchor.Code.ShouldBe("line 1");
    }

    [Fact]
    public async Task StartAThreadOnAnUnchangedFile()
    {
        var thread = await fixture.ThreadAsync(7, 7, file: "src/b.cs");

        thread.Anchor.ShouldNotBeNull().Code.ShouldBe("line 7");
    }

    [Theory]
    [InlineData("missing.cs", "head", 1, 1, "x", "invalid-file")]
    [InlineData("src/b.cs", "base", 1, 1, "x", "invalid-side")]
    [InlineData("src/a.cs", "left", 1, 1, "x", "invalid-side")]
    [InlineData("src/a.cs", "head", 0, 1, "x", "invalid-lines")]
    [InlineData("src/a.cs", "head", 5, 4, "x", "invalid-lines")]
    [InlineData("src/a.cs", "head", 60, 61, "x", "invalid-lines")]
    [InlineData("src/a.cs", "head", 1, 1, "   ", "invalid-body")]
    public async Task RefuseAnInvalidThread(string file, string side, int start, int end, string body, string code)
    {
        var exception = await Should.ThrowAsync<ReviewRequestException>(
            () => Comments.CreateThreadAsync(Review, new NewThread(file, side, start, end, body), Ct));

        exception.Kind.ShouldBe(ReviewErrorKind.Invalid);
        exception.Code.ShouldBe(code);
        (await fixture.StateAsync()).Threads.ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseABodyLongerThanTheLimit()
    {
        var exception = await Should.ThrowAsync<ReviewRequestException>(() => fixture.ThreadAsync(1, 1, new string('x', 20_001)));

        exception.Code.ShouldBe("invalid-body");
    }

    [Fact]
    public async Task KeepEveryDraft_WhenFiftyAreCreatedAtOnce()
    {
        await Task.WhenAll(Enumerable.Range(1, 50).Select(number => fixture.ThreadAsync(number, number, $"draft {number}")));

        var saved = new ReviewStateStore(Review.Target.Location.GitDir, "feature", Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance).Load();
        saved.Threads.Count.ShouldBe(50);
    }

    [Fact]
    public async Task AddEditAndDeleteDraftReplies()
    {
        var thread = await fixture.ThreadAsync(1, 1);

        var reply = await Comments.AddDraftReplyAsync(Review, thread.Id, "And here", Ct);
        var edited = await Comments.EditDraftAsync(Review, reply.Id, "And here too", Ct);
        await Comments.DeleteDraftAsync(Review, thread.Comments[0].Id, Ct);

        edited.Body.ShouldBe("And here too");
        var saved = (await fixture.FindThreadAsync(thread.Id)).ShouldNotBeNull();
        saved.Comments.ShouldHaveSingleItem().Body.ShouldBe("And here too");
    }

    [Fact]
    public async Task DeleteTheThread_WhenItsLastDraftIsDeleted()
    {
        var thread = await fixture.ThreadAsync(1, 1);

        await Comments.DeleteDraftAsync(Review, thread.Comments[0].Id, Ct);

        (await fixture.StateAsync()).Threads.ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseToChangeOrDeleteASentComment()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);

        var edit = await Should.ThrowAsync<ReviewRequestException>(() => Comments.EditDraftAsync(Review, thread.Comments[0].Id, "new", Ct));
        var delete = await Should.ThrowAsync<ReviewRequestException>(() => Comments.DeleteDraftAsync(Review, thread.Comments[0].Id, Ct));

        edit.Code.ShouldBe("not-a-draft");
        delete.Code.ShouldBe("not-a-draft");
    }

    [Fact]
    public async Task ReportUnknownThreadsAndComments()
    {
        var reply = await Should.ThrowAsync<ReviewRequestException>(() => Comments.AddDraftReplyAsync(Review, "t_missing", "x", Ct));
        var edit = await Should.ThrowAsync<ReviewRequestException>(() => Comments.EditDraftAsync(Review, "c_missing", "x", Ct));

        reply.Kind.ShouldBe(ReviewErrorKind.NotFound);
        edit.Kind.ShouldBe(ReviewErrorKind.NotFound);
    }

    [Fact]
    public async Task ResolveAndReopenAThread()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);

        await Comments.SetResolvedAsync(Review, thread.Id, true, Ct);
        var resolved = (await fixture.FindThreadAsync(thread.Id))!.Resolved;
        await Comments.SetResolvedAsync(Review, thread.Id, false, Ct);

        resolved.ShouldBeTrue();
        (await fixture.FindThreadAsync(thread.Id))!.Resolved.ShouldBeFalse();
    }

    [Fact]
    public async Task KeepTheThreadOpen_WhenTheAgentsResolvingReplyAsksSomething()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);

        var result = await Comments.AgentReplyAsync(Review, thread.Id, "Done in `3052d6e`. Do you want the same in the V2 handler?", true, Ct);

        result.Resolved.ShouldBeFalse();
        result.Note.ShouldNotBeNull();
        (await fixture.FindThreadAsync(thread.Id))!.Resolved.ShouldBeFalse();
    }

    [Fact]
    public async Task MarkAResolvedThreadDismissed_UntilItGetsANewComment()
    {
        // Arrange
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);
        await Comments.AgentReplyAsync(Review, thread.Id, "Fixed", true, Ct);
        using var page = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        // Act
        await Comments.DismissThreadAsync(Review, thread.Id, Ct);
        var dismissed = (await Comments.ListAsync(Review, Ct)).Single(view => view.Id == thread.Id).Dismissed;
        await Comments.AgentReplyAsync(Review, thread.Id, "One more thing", true, Ct);

        // Assert
        dismissed.ShouldBeTrue();
        page.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBe(new ThreadsUpdated(Review.Id, "dismissed"));
        (await Comments.ListAsync(Review, Ct)).Single(view => view.Id == thread.Id).Dismissed.ShouldBeFalse();
    }

    [Fact]
    public async Task KeepADismissedThreadDismissed_WhenANewSessionOpensTheReview()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);
        await Comments.AgentReplyAsync(Review, thread.Id, "Fixed", true, Ct);
        await Comments.DismissThreadAsync(Review, thread.Id, Ct);

        using var nextSession = Services();
        var registry = nextSession.GetRequiredService<ReviewRegistry>();
        var reopened = registry.Find((await registry.OpenAsync(fixture.Repo.Root, null, null, Ct)).Id)!;

        (await nextSession.GetRequiredService<ReviewComments>().ListAsync(reopened, Ct)).ShouldHaveSingleItem().Dismissed.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseToDismissAThreadThatIsNotResolved()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);

        var exception = await Should.ThrowAsync<ReviewRequestException>(() => Comments.DismissThreadAsync(Review, thread.Id, Ct));

        exception.Code.ShouldBe("thread-not-resolved");
    }

    [Fact]
    public async Task RefuseToResolveAThreadWithOnlyDrafts()
    {
        var thread = await fixture.ThreadAsync(1, 1);

        var exception = await Should.ThrowAsync<ReviewRequestException>(() => Comments.SetResolvedAsync(Review, thread.Id, true, Ct));

        exception.Code.ShouldBe("thread-has-only-drafts");
    }

    [Fact]
    public async Task SendEveryDraftAsOneBatch_AndWithdrawTheFinish()
    {
        var first = await fixture.ThreadAsync(1, 1, "one");
        await fixture.ThreadAsync(5, 6, "two");
        await fixture.ThreadAsync(2, 2, "three", file: "src/b.cs");
        await Comments.FinishAsync(Review, FinishChoices.None, Ct);
        await fixture.ThreadAsync(3, 3, "four");

        var sent = await Comments.SendAsync(Review, Ct);

        sent.ShouldBe(new SendResult("b_0002", 1));
        var state = await fixture.StateAsync();
        state.Finished.ShouldBeNull();
        var batch = state.Batches[^1];
        batch.Kind.ShouldBe(BatchKind.Feedback);
        batch.Finishes.ShouldBeFalse();
        batch.CommentIds.Count.ShouldBe(1);
        batch.Head.ShouldBe(Review.Snapshot.Head);
        state.Threads.SelectMany(thread => thread.Comments).ShouldAllBe(comment => comment.State == CommentState.Sent);
        state.Threads.First(thread => thread.Id == first.Id).Comments[0].BatchId.ShouldBe("b_0001");
    }

    [Fact]
    public async Task RefuseToSend_WhenThereAreNoDrafts()
    {
        var exception = await Should.ThrowAsync<ReviewRequestException>(() => Comments.SendAsync(Review, Ct));

        exception.Code.ShouldBe("no-drafts");
        exception.Kind.ShouldBe(ReviewErrorKind.Conflict);
    }

    [Fact]
    public async Task FinishAtTheBranchTip_SendingEveryDraftWithIt()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.ThreadAsync(2, 2);

        var finished = await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        finished.Head.ShouldBe(Review.Snapshot.Head);
        finished.SentComments.ShouldBe(2);
        var state = await fixture.StateAsync();
        state.Finished.ShouldBe(new ReviewFinish(finished.FinishedAt, finished.Head));
        var batch = state.Batches.ShouldHaveSingleItem();
        batch.Kind.ShouldBe(BatchKind.Feedback);
        batch.Finishes.ShouldBeTrue();
        batch.CommentIds.Count.ShouldBe(2);
        state.Threads.SelectMany(thread => thread.Comments).ShouldAllBe(comment => comment.State == CommentState.Sent);
    }

    [Fact]
    public async Task FinishWithAFinishBatch_WhenThereAreNoDrafts()
    {
        var finished = await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        finished.SentComments.ShouldBe(0);
        var state = await fixture.StateAsync();
        state.Batches.ShouldHaveSingleItem().Kind.ShouldBe(BatchKind.Finish);
        state.Batches[0].CommentIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReturnTheExistingFinish_WhenFinishedAgainAtTheSameTipWithNoDrafts()
    {
        var first = await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        var again = await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        again.ShouldBe(new FinishResult(first.FinishedAt, first.Head, 0));
        var state = await fixture.StateAsync();
        state.Batches.ShouldHaveSingleItem().Kind.ShouldBe(BatchKind.Finish);
        state.Finished.ShouldBe(new ReviewFinish(first.FinishedAt, first.Head));
    }

    [Fact]
    public async Task SendTheNewDrafts_WhenFinishedAgainAtTheSameTip()
    {
        await Comments.FinishAsync(Review, FinishChoices.None, Ct);
        await fixture.ThreadAsync(1, 1);

        var again = await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        again.SentComments.ShouldBe(1);
        var state = await fixture.StateAsync();
        state.Batches.Count.ShouldBe(2);
        state.Batches[^1].Finishes.ShouldBeTrue();
        state.Batches[^1].CreatedAt.ShouldBe(again.FinishedAt);
    }

    [Fact]
    public async Task ReopenAFinishedReview_SoTheAgentIsNotToldItIsFinished()
    {
        await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        await Comments.ReopenAsync(Review, Ct);

        var state = await fixture.StateAsync();
        state.Finished.ShouldBeNull();
        state.Batches.ShouldHaveSingleItem().DeliveredAt.ShouldNotBeNull();
        var waiter = fixture.Services.GetRequiredService<FeedbackWaiter>();
        (await waiter.PeekAsync(Review, TimeSpan.Zero, Ct)).Status.ShouldBe("none");
    }

    [Fact]
    public async Task KeepTheCommentsSentWithAFinish_WhenTheReviewIsReopened()
    {
        await fixture.ThreadAsync(1, 1);
        await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        await Comments.ReopenAsync(Review, Ct);

        var waiter = fixture.Services.GetRequiredService<FeedbackWaiter>();
        var feedback = await waiter.WaitAsync(Review, TimeSpan.Zero, null, Ct);
        feedback.Status.ShouldBe("feedback");
        feedback.Comments!.Count.ShouldBe(1);
        feedback.Finished.ShouldBeNull();
    }

    [Fact]
    public async Task AnnounceTheReopen_OnlyWhenTheReviewWasFinished()
    {
        await Comments.FinishAsync(Review, FinishChoices.None, Ct);
        using var subscription = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        await Comments.ReopenAsync(Review, Ct);
        await Comments.ReopenAsync(Review, Ct);

        subscription.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBeOfType<ReviewUpdated>();
        subscription.Reader.TryRead(out _).ShouldBeFalse();
    }

    [Fact]
    public async Task AddAnAgentReply_AndResolveOnlyWhenAsked()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);

        var question = await Comments.AgentReplyAsync(Review, thread.Id, "Why should this be async?", null, Ct);
        var fixedIt = await Comments.AgentReplyAsync(Review, thread.Id, "Fixed in 9c1e2f0", true, Ct);

        question.Resolved.ShouldBeFalse();
        fixedIt.Resolved.ShouldBeTrue();
        var comments = (await fixture.FindThreadAsync(thread.Id))!.Comments;
        comments.Count.ShouldBe(3);
        comments[2].Author.ShouldBe(CommentAuthor.Agent);
        comments[2].State.ShouldBe(CommentState.Sent);
        comments[2].Commit.ShouldBe(Review.Snapshot.Head);
    }

    [Fact]
    public async Task RefuseAnAgentReplyToAnUnknownThreadOrWithoutText()
    {
        var thread = await fixture.ThreadAsync(1, 1);

        var unknown = await Should.ThrowAsync<ReviewRequestException>(() => Comments.AgentReplyAsync(Review, "t_missing", "x", null, Ct));
        var empty = await Should.ThrowAsync<ReviewRequestException>(() => Comments.AgentReplyAsync(Review, thread.Id, " ", null, Ct));

        unknown.Message.ShouldBe($"Thread t_missing does not exist in review {Review.Id}.");
        empty.Code.ShouldBe("invalid-body");
        (await fixture.FindThreadAsync(thread.Id))!.Comments.Count.ShouldBe(1);
    }

    [Fact]
    public async Task BuildAFirstCommentWithItsCode()
    {
        var thread = await fixture.ThreadAsync(40, 42);
        await Comments.SendAsync(Review, Ct);

        var feedback = await FeedbackOfLastBatchAsync();

        feedback.ShouldHaveSingleItem().ShouldBe(new FeedbackComment(
            thread.Id,
            thread.Comments[0].Id,
            "src/a.cs",
            "head",
            [40, 42],
            Review.Snapshot.Head,
            "line 40\nline 41\nline 42",
            "Use a guard clause.",
            false,
            null), new FeedbackComparer());
    }

    [Fact]
    public async Task BuildAReplyThatSaysWhatItAnswers()
    {
        var thread = await fixture.ThreadAsync(40, 42);
        await Comments.SendAsync(Review, Ct);
        await Comments.AgentReplyAsync(Review, thread.Id, "Done, extracted a method", null, Ct);
        await Comments.AddDraftReplyAsync(Review, thread.Id, "Name it after what it checks", Ct);
        await Comments.SendAsync(Review, Ct);

        var reply = (await FeedbackOfLastBatchAsync()).ShouldHaveSingleItem();

        reply.Body.ShouldBe("Name it after what it checks");
        reply.Lines.ShouldBe([40, 42]);
        reply.ReplyTo.ShouldBe(new ReplyTo("exocode", "Agent", "Done, extracted a method"));
    }

    [Fact]
    public async Task BuildAnOutdatedReplyFromTheOriginalAnchor()
    {
        var thread = await fixture.ThreadAsync(40, 42);
        await Comments.SendAsync(Review, Ct);
        var anchorCommit = Review.Snapshot.Head;
        fixture.Repo.Write("src/a.cs", CommentFixture.Lines(60, number => number is 1 or 41 ? $"changed {number}" : $"line {number}")).Commit();
        await fixture.Registry.RefreshAsync(Ct);
        await Comments.AddDraftReplyAsync(Review, thread.Id, "Still wrong", Ct);
        await Comments.SendAsync(Review, Ct);

        var reply = (await FeedbackOfLastBatchAsync()).ShouldHaveSingleItem();

        reply.Outdated.ShouldBeTrue();
        reply.Lines.ShouldBe([40, 42]);
        reply.Commit.ShouldBe(anchorCommit);
        reply.Code.ShouldBe("line 40\nline 41\nline 42");
    }

    [Fact]
    public async Task OrderFeedbackByFileThenLine()
    {
        await fixture.ThreadAsync(9, 9, "b9", file: "src/b.cs");
        await fixture.ThreadAsync(30, 30, "a30");
        await fixture.ThreadAsync(3, 3, "a3");

        await Comments.SendAsync(Review, Ct);

        (await FeedbackOfLastBatchAsync()).Select(comment => comment.Body).ShouldBe(["a3", "a30", "b9"]);
    }

    [Fact]
    public async Task RefuseChanges_WhenTheReviewIsClosed()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await fixture.Registry.CloseAsync(Review, Ct);

        var create = await Should.ThrowAsync<ReviewRequestException>(() => fixture.ThreadAsync(2, 2));
        var send = await Should.ThrowAsync<ReviewRequestException>(() => Comments.SendAsync(Review, Ct));
        var reply = await Should.ThrowAsync<ReviewRequestException>(() => Comments.AgentReplyAsync(Review, thread.Id, "x", null, Ct));

        create.Code.ShouldBe("review-closed");
        send.Code.ShouldBe("review-closed");
        reply.Message.ShouldBe($"Review {Review.Id} is closed. Call open_review to reopen it.");
    }

    [Fact]
    public async Task AnnounceThreadChangesOnTheEventStream()
    {
        using var subscription = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        var thread = await fixture.ThreadAsync(1, 1);
        await Comments.SendAsync(Review, Ct);
        await Comments.AgentReplyAsync(Review, thread.Id, "ok", true, Ct);

        List<ReviewEvent> received = [];
        while (subscription.Reader.TryRead(out var update))
        {
            received.Add(update);
        }

        received.OfType<ThreadsUpdated>().Select(update => update.Reason).ShouldBe(["drafts", "sent", "agent-reply"]);
    }

    [Fact]
    public async Task StartAThreadOnTheStepsCurrentLines_WithTheNoteFirst_WhenReplyingToAStep()
    {
        var explained = await ExplainAsync("Retries happen here", 40, 52);
        fixture.Repo.Write("src/a.cs", "new 1\nnew 2\n" + CommentFixture.Lines(60, number => number == 1 ? "changed 1" : $"line {number}"));
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var thread = await Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why three times?", Ct);

        (thread.File, thread.Side, thread.StartLine, thread.EndLine).ShouldBe(("src/a.cs", "head", 42, 54));
        thread.Comments.Select(comment => (comment.Author.Kind, comment.Body, comment.State)).ShouldBe(
            [("agent", "Retries happen here", "sent"), ("developer", "Why three times?", "draft")]);
        var step = (await Explanations.ListAsync(Review, Ct)).ShouldHaveSingleItem().Steps.ShouldHaveSingleItem();
        step.ThreadId.ShouldBe(thread.Id);
    }

    [Fact]
    public async Task SendTheReplyWithTheNoteItAnswers()
    {
        var explained = await ExplainAsync("Retries happen here, three times with backoff", 40, 52);
        await Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why three times?", Ct);
        await Comments.SendAsync(Review, Ct);

        var reply = (await FeedbackOfLastBatchAsync()).ShouldHaveSingleItem();

        reply.File.ShouldBe("src/a.cs");
        reply.Lines.ShouldBe([40, 52]);
        reply.Body.ShouldBe("Why three times?");
        reply.ReplyTo.ShouldBe(new ReplyTo("exocode", "Agent", "Retries happen here, three times with backoff"));
    }

    [Fact]
    public async Task RefuseASecondReplyToTheSameStep()
    {
        var explained = await ExplainAsync("Retries happen here", 40, 52);
        await Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why?", Ct);

        var refused = await Should.ThrowAsync<ReviewRequestException>(
            () => Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "And again?", Ct));

        refused.Code.ShouldBe("step-answered");
    }

    [Fact]
    public async Task DeleteTheStepReply_AndShowTheNoteAgain_WhenItsDraftIsDeleted()
    {
        var explained = await ExplainAsync("Retries happen here", 40, 52);
        var thread = await Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why?", Ct);

        await Comments.DeleteDraftAsync(Review, thread.Comments[^1].Id, Ct);

        (await Comments.ListAsync(Review, Ct)).ShouldBeEmpty();
        (await Explanations.ListAsync(Review, Ct)).ShouldHaveSingleItem().Steps.ShouldHaveSingleItem().ThreadId.ShouldBeNull();
        var again = await Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why, then?", Ct);
        again.Comments.Count.ShouldBe(2);
    }

    [Fact]
    public async Task RefuseAReplyToAStepWhoseLinesChanged()
    {
        var explained = await ExplainAsync("Retries happen here", 40, 52);
        fixture.Repo.Write("src/a.cs", CommentFixture.Lines(60, number => number == 1 ? "changed 1" : number == 45 ? "edited 45" : $"line {number}"));
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var refused = await Should.ThrowAsync<ReviewRequestException>(
            () => Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why?", Ct));

        refused.Code.ShouldBe("step-lines-changed");
        (await Comments.ListAsync(Review, Ct)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("x_0000000000", 0, "explanation-not-found")]
    [InlineData(null, 3, "step-not-found")]
    public async Task RefuseAReplyToAStepThatDoesNotExist(string? explanationId, int index, string code)
    {
        var explained = await ExplainAsync("Retries happen here", 40, 52);

        var refused = await Should.ThrowAsync<ReviewRequestException>(
            () => Comments.ReplyToStepAsync(Review, explanationId ?? explained.ExplanationId, index, "Why?", Ct));

        refused.Kind.ShouldBe(ReviewErrorKind.NotFound);
        refused.Code.ShouldBe(code);
    }

    [Fact]
    public async Task KeepTheThreadStartedFromAStep_WhenTheExplanationIsDismissed()
    {
        var explained = await ExplainAsync("Retries happen here", 40, 52);
        var thread = await Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Why?", Ct);

        await Explanations.DismissAsync(Review, explained.ExplanationId, Ct);

        (await Comments.ListAsync(Review, Ct)).ShouldHaveSingleItem().Id.ShouldBe(thread.Id);
    }

    [Fact]
    public async Task RefuseToSend_WhenThereAreOnlyExplanations()
    {
        await ExplainAsync("A note", 10, 12);

        var refused = await Should.ThrowAsync<ReviewRequestException>(() => Comments.SendAsync(Review, Ct));

        refused.Code.ShouldBe("no-drafts");
    }

    private ReviewExplanations Explanations => fixture.Services.GetRequiredService<ReviewExplanations>();

    private Task<ExplainResult> ExplainAsync(string note, int startLine, int endLine) =>
        Explanations.ExplainAsync(Review, "Retries", "How retries work.", [new ExplanationStepRequest("src/a.cs", startLine, endLine, "head", note)], Ct);

    private async Task<IReadOnlyList<FeedbackComment>> FeedbackOfLastBatchAsync()
    {
        var state = await fixture.StateAsync();
        return FeedbackComments.Of(state, state.Batches[^1]);
    }

    private sealed class FeedbackComparer : IEqualityComparer<FeedbackComment>
    {
        public bool Equals(FeedbackComment? x, FeedbackComment? y) =>
            x is not null && y is not null
            && x with { Lines = null } == y with { Lines = null }
            && (x.Lines ?? []).SequenceEqual(y.Lines ?? []);

        public int GetHashCode(FeedbackComment obj) => obj.ThreadId.GetHashCode(StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoreTheHumanReviewRequest_OnTheFinishAndItsBatch()
    {
        var finished = await Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        finished.RequestHumanReview.ShouldBeTrue();
        var state = await fixture.StateAsync();
        state.Finished.ShouldBe(new ReviewFinish(finished.FinishedAt, finished.Head, true));
        state.Batches.ShouldHaveSingleItem().RequestHumanReview.ShouldBeTrue();
    }

    [Fact]
    public async Task StoreTheHumanReviewRequest_OnTheDraftsSentWithTheFinish()
    {
        await fixture.ThreadAsync(1, 1);

        await Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        var batch = (await fixture.StateAsync()).Batches.ShouldHaveSingleItem();
        batch.Finishes.ShouldBeTrue();
        batch.RequestHumanReview.ShouldBeTrue();
    }

    [Fact]
    public async Task FinishAgain_WhenTheHumanReviewChoiceChangesAtTheSameTip()
    {
        await Comments.FinishAsync(Review, FinishChoices.None, Ct);

        var again = await Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        again.RequestHumanReview.ShouldBeTrue();
        var state = await fixture.StateAsync();
        state.Finished.ShouldNotBeNull().RequestHumanReview.ShouldBeTrue();
        state.Batches[^1].RequestHumanReview.ShouldBeTrue();
    }

    [Fact]
    public async Task ClearTheHumanReviewRequest_WhenTheReviewIsReopened()
    {
        await fixture.ThreadAsync(1, 1);
        await Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        await Comments.ReopenAsync(Review, Ct);

        var state = await fixture.StateAsync();
        state.Finished.ShouldBeNull();
        state.Batches.ShouldHaveSingleItem().RequestHumanReview.ShouldBeFalse();
        var waiter = fixture.Services.GetRequiredService<FeedbackWaiter>();
        (await waiter.WaitAsync(Review, TimeSpan.Zero, null, Ct)).RequestHumanReview.ShouldBeNull();
    }

    [Fact]
    public async Task StoreThePullRequestRequest_OnTheFinishAndItsBatch()
    {
        var finished = await Comments.FinishAsync(Review, new FinishChoices(CreatePullRequest: true), Ct);

        finished.CreatePullRequest.ShouldBeTrue();
        finished.RequestHumanReview.ShouldBeFalse();
        var state = await fixture.StateAsync();
        state.Finished.ShouldBe(new ReviewFinish(finished.FinishedAt, finished.Head, CreatePullRequest: true));
        state.Batches.ShouldHaveSingleItem().CreatePullRequest.ShouldBeTrue();
    }

    [Fact]
    public async Task StoreThePullRequestRequest_OnTheDraftsSentWithTheFinish()
    {
        await fixture.ThreadAsync(1, 1);

        await Comments.FinishAsync(Review, new FinishChoices(CreatePullRequest: true), Ct);

        var batch = (await fixture.StateAsync()).Batches.ShouldHaveSingleItem();
        batch.Finishes.ShouldBeTrue();
        batch.CreatePullRequest.ShouldBeTrue();
    }

    [Fact]
    public async Task StoreTheOutcome_OnTheFinishAndItsBatch()
    {
        var finished = await Comments.FinishAsync(Review, new FinishChoices(Outcome: ReviewOutcome.ApproveWithComments), Ct);

        finished.ReviewOutcome.ShouldBe(ReviewOutcome.ApproveWithComments);
        var state = await fixture.StateAsync();
        state.Finished.ShouldBe(new ReviewFinish(finished.FinishedAt, finished.Head, Outcome: ReviewOutcome.ApproveWithComments));
        state.Batches.ShouldHaveSingleItem().Outcome.ShouldBe(ReviewOutcome.ApproveWithComments);
    }

    [Fact]
    public async Task ClearTheOutcome_WhenTheReviewIsReopened()
    {
        await fixture.ThreadAsync(1, 1);
        await Comments.FinishAsync(Review, new FinishChoices(Outcome: ReviewOutcome.Approve), Ct);

        await Comments.ReopenAsync(Review, Ct);

        var state = await fixture.StateAsync();
        state.Batches.ShouldHaveSingleItem().Outcome.ShouldBeNull();
        var waiter = fixture.Services.GetRequiredService<FeedbackWaiter>();
        var result = await waiter.WaitAsync(Review, TimeSpan.Zero, null, Ct);
        result.ReviewOutcome.ShouldBeNull();
        result.NextSteps.ShouldBeNull();
    }

    [Fact]
    public async Task ClearThePullRequestRequest_WhenTheReviewIsReopened()
    {
        await fixture.ThreadAsync(1, 1);
        await Comments.FinishAsync(Review, new FinishChoices(CreatePullRequest: true), Ct);

        await Comments.ReopenAsync(Review, Ct);

        var state = await fixture.StateAsync();
        state.Finished.ShouldBeNull();
        state.Batches.ShouldHaveSingleItem().CreatePullRequest.ShouldBeFalse();
        var waiter = fixture.Services.GetRequiredService<FeedbackWaiter>();
        (await waiter.WaitAsync(Review, TimeSpan.Zero, null, Ct)).CreatePullRequest.ShouldBeNull();
    }
}
