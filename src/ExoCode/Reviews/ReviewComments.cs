using System.Security.Cryptography;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>A developer's request to start a thread.</summary>
public sealed record NewThread(string? File, string? Side, int StartLine, int EndLine, string? Body);

/// <summary>Writes, sends and answers the comments of a review; every change is saved before it returns.</summary>
public sealed class ReviewComments(GitReader git, ReviewEvents events, ReviewExplanations explanations, TimeProvider time)
{
    public const int MaxBodyLength = 20_000;

    public async Task<IReadOnlyList<ThreadView>> ListAsync(OpenReview review, CancellationToken cancellationToken)
    {
        using (await review.LockAsync(cancellationToken))
        {
            return ThreadViews.All(review.State, review.AzureDevOps.Current);
        }
    }

    /// <summary>Starts a thread holding one draft, anchored to the code it was written on.</summary>
    public async Task<ThreadView> CreateThreadAsync(OpenReview review, NewThread request, CancellationToken cancellationToken)
    {
        var body = ValidBody(request.Body);
        var side = ReviewSides.Parse(request.Side);
        var snapshot = review.Snapshot;
        var content = await SideContent.FindAsync(git, review, snapshot, request.File, side, cancellationToken);
        var now = Now();
        var thread = await NewThreadAsync(
            review, request.File!, side, content, request.StartLine, request.EndLine, [Draft(body, snapshot.Head, now)], now, cancellationToken);

        using (await LockOpenAsync(review, cancellationToken))
        {
            review.State.Threads.Add(thread);
            review.Save();
            Publish(review, "drafts");
            return ThreadView.Of(thread);
        }
    }

    /// <summary>
    /// Starts a thread on an explanation step's current lines: the step's note as the agent's first comment, then the
    /// developer's draft. The diff then shows the thread in place of the note.
    /// </summary>
    /// <exception cref="ReviewRequestException">The step does not exist, was already answered, or its lines changed.</exception>
    public async Task<ThreadView> ReplyToStepAsync(
        OpenReview review, string explanationId, int index, string? body, CancellationToken cancellationToken)
    {
        var text = ValidBody(body);
        var (step, side, content) = await explanations.FindStepAsync(review, explanationId, index, cancellationToken);
        if (step.ThreadId is not null)
        {
            throw StepAnswered();
        }

        if (content is null)
        {
            throw ReviewRequestException.Conflict(
                "step-lines-changed", "The code on this step's lines changed since the agent explained it, so the note no longer fits it.");
        }

        var snapshot = review.Snapshot;
        var now = Now();
        var note = new ReviewComment
        {
            Id = NewId("c_"),
            Author = CommentAuthor.Agent,
            Body = step.Note,
            State = CommentState.Sent,
            Commit = snapshot.Head,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var thread = await NewThreadAsync(
            review, step.File, side, content, step.StartLine, step.EndLine, [note, Draft(text, snapshot.Head, now)], now, cancellationToken);

        int count;
        using (await LockOpenAsync(review, cancellationToken))
        {
            var saved = ReviewExplanations.Find(review, explanationId).Steps[index];
            if (saved.ThreadId is not null)
            {
                throw StepAnswered();
            }

            saved.ThreadId = thread.Id;
            review.State.Threads.Add(thread);
            review.Save();
            count = review.State.Explanations.Count;
        }

        Publish(review, "drafts");
        events.Publish(new ExplanationsUpdated(review.Id, count));
        return ThreadView.Of(thread);
    }

    public async Task<CommentView> AddDraftReplyAsync(
        OpenReview review, string threadId, string? body, CancellationToken cancellationToken)
    {
        var text = ValidBody(body);
        using (await LockOpenAsync(review, cancellationToken))
        {
            var thread = FindThread(review, threadId);
            var comment = Draft(text, review.Snapshot.Head, Now());
            thread.Comments.Add(comment);
            review.Save();
            Publish(review, "drafts");
            return CommentView.Of(comment);
        }
    }

    public async Task<CommentView> EditDraftAsync(
        OpenReview review, string commentId, string? body, CancellationToken cancellationToken)
    {
        var text = ValidBody(body);
        using (await LockOpenAsync(review, cancellationToken))
        {
            var (_, comment) = FindDraft(review, commentId);
            comment.Body = text;
            comment.UpdatedAt = Now();
            review.Save();
            Publish(review, "drafts");
            return CommentView.Of(comment);
        }
    }

    /// <summary>
    /// Deletes a draft, and its thread when it was the thread's last comment. A step reply left with only the
    /// agent's note goes too, so the step shows its note again.
    /// </summary>
    public async Task DeleteDraftAsync(OpenReview review, string commentId, CancellationToken cancellationToken)
    {
        using (await LockOpenAsync(review, cancellationToken))
        {
            var state = review.State;
            var (thread, comment) = FindDraft(review, commentId);
            thread.Comments.Remove(comment);

            var answered = thread.Comments.All(remaining => remaining.Author == CommentAuthor.Agent)
                ? state.Explanations.SelectMany(explanation => explanation.Steps).FirstOrDefault(step => step.ThreadId == thread.Id)
                : null;
            if (answered is not null)
            {
                answered.ThreadId = null;
            }

            // The local entry of an Azure DevOps thread also holds its resolved flag.
            if (answered is not null || (thread.Comments.Count == 0 && !(thread.IsAzureDevOps && thread.Resolved)))
            {
                state.Threads.Remove(thread);
            }

            review.Save();
            Publish(review, "drafts");
            if (answered is not null)
            {
                events.Publish(new ExplanationsUpdated(review.Id, state.Explanations.Count));
            }
        }
    }

    public async Task SetResolvedAsync(OpenReview review, string threadId, bool resolved, CancellationToken cancellationToken)
    {
        using (await LockOpenAsync(review, cancellationToken))
        {
            var thread = FindThread(review, threadId);
            if (!thread.IsAzureDevOps && !thread.HasSentComment)
            {
                throw ReviewRequestException.Conflict("thread-has-only-drafts", "A thread with only drafts cannot be resolved.");
            }

            thread.Resolved = resolved;
            review.Save();
            Publish(review, "resolved");
        }
    }

    /// <summary>Hides a resolved or Azure DevOps closed thread from the page until it gets a new comment.</summary>
    /// <exception cref="ReviewRequestException">The thread does not exist or is still open.</exception>
    public async Task DismissThreadAsync(OpenReview review, string threadId, CancellationToken cancellationToken)
    {
        using (await LockOpenAsync(review, cancellationToken))
        {
            var thread = ThreadViews.All(review.State, review.AzureDevOps.Current).FirstOrDefault(view => view.Id == threadId)
                ?? throw ReviewRequestException.NotFound("thread-not-found", $"Thread {threadId} does not exist in review {review.Id}.");
            if (thread.Open || thread.Comments.Count == 0)
            {
                throw ReviewRequestException.Conflict("thread-not-resolved", "Only a resolved or closed thread can be dismissed.");
            }

            review.State.Dismissed[threadId] = thread.Comments[^1].Id;
            review.Save();
            Publish(review, "dismissed");
        }
    }

    /// <summary>Sends every draft to the agent as one feedback batch and withdraws a finish.</summary>
    public async Task<SendResult> SendAsync(OpenReview review, CancellationToken cancellationToken)
    {
        using (await LockOpenAsync(review, cancellationToken))
        {
            var batch = SendDrafts(review, finishes: false, Now())
                ?? throw ReviewRequestException.Conflict("no-drafts", "There are no drafts to send.");
            var wasFinished = review.State.Finished is not null;
            review.State.Finished = null;
            review.Save();
            review.SignalFeedback();

            Publish(review, "sent");
            if (wasFinished)
            {
                events.Publish(new ReviewUpdated(review.Id, review.Snapshot.Head));
            }

            return new SendResult(batch.Id, batch.CommentIds.Count);
        }
    }

    /// <summary>
    /// Finishes the review at the current branch tip, sending every draft with it so the agent handles them first.
    /// Finishing again at the same tip with no drafts and the same choices returns the existing finish.
    /// </summary>
    public async Task<FinishResult> FinishAsync(OpenReview review, FinishChoices choices, CancellationToken cancellationToken)
    {
        using (await LockOpenAsync(review, cancellationToken))
        {
            var state = review.State;
            var head = review.Snapshot.Head;
            var drafts = state.Drafts();
            if (state.Finished is { } finished && finished.Head == head && drafts.Count == 0 && finished.Choices == choices)
            {
                return FinishResult.Of(finished.At, finished.Head, 0, finished.Choices);
            }

            var now = Now();
            var sent = SendDrafts(review, finishes: true, now);
            if (sent is not null)
            {
                sent.Choices = choices;
            }
            else
            {
                state.Batches.Add(new FeedbackBatch
                {
                    Id = NextBatchId(state),
                    Kind = BatchKind.Finish,
                    CreatedAt = now,
                    Head = head,
                    Choices = choices,
                });
            }

            state.Finished = new ReviewFinish(now, head, choices.RequestHumanReview, choices.CreatePullRequest, choices.Outcome);
            review.Save();
            review.SignalFeedback();

            if (sent is not null)
            {
                Publish(review, "sent");
            }

            events.Publish(new ReviewUpdated(review.Id, head));
            return FinishResult.Of(now, head, sent?.CommentIds.Count ?? 0, choices);
        }
    }

    /// <summary>Undoes a finish, so the agent's next wait does not return finished.</summary>
    public async Task ReopenAsync(OpenReview review, CancellationToken cancellationToken)
    {
        using (await LockOpenAsync(review, cancellationToken))
        {
            if (!review.State.WithdrawFinish(Now()))
            {
                return;
            }

            review.Save();
            events.Publish(new ReviewUpdated(review.Id, review.Snapshot.Head));
        }
    }

    /// <summary>Moves every draft into a new feedback batch sent at <paramref name="now"/>; null when there are none. Call under the review's lock.</summary>
    private static FeedbackBatch? SendDrafts(OpenReview review, bool finishes, DateTime now)
    {
        var state = review.State;
        var drafts = state.Drafts();
        if (drafts.Count == 0)
        {
            return null;
        }

        var batch = new FeedbackBatch
        {
            Id = NextBatchId(state),
            Kind = BatchKind.Feedback,
            CreatedAt = now,
            Head = review.Snapshot.Head,
            CommentIds = [.. drafts.Select(comment => comment.Id)],
            Finishes = finishes,
        };
        foreach (var comment in drafts)
        {
            comment.State = CommentState.Sent;
            comment.BatchId = batch.Id;
            comment.UpdatedAt = now;
        }

        state.Batches.Add(batch);
        return batch;
    }

    /// <summary>Adds the agent's reply; <paramref name="resolved"/> resolves, reopens or, when null, keeps the thread's state.</summary>
    public async Task<AgentReplyResult> AgentReplyAsync(
        OpenReview review, string threadId, string? body, bool? resolved, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw ReviewRequestException.Invalid("invalid-body", "The reply has no text.");
        }

        var text = ValidBody(body);
        using (await LockOpenAsync(review, cancellationToken))
        {
            var thread = FindThread(review, threadId);

            var now = Now();
            var comment = new ReviewComment
            {
                Id = NewId("c_"),
                Author = CommentAuthor.Agent,
                Body = text,
                State = CommentState.Sent,
                Commit = review.Snapshot.Head,
                CreatedAt = now,
                UpdatedAt = now,
            };
            thread.Comments.Add(comment);
            var keptOpen = resolved == true && Exo.Platform.Conversations.ReplyText.AsksAQuestion(text);
            if (resolved is { } value)
            {
                thread.Resolved = value && !keptOpen;
            }

            review.Save();
            Publish(review, "agent-reply");
            return new AgentReplyResult(thread.Id, comment.Id, thread.Resolved, keptOpen ? Exo.Platform.Conversations.ReplyText.KeptOpen : null);
        }
    }

    internal static string NewId(string prefix) => prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(5));

    private static async Task<IDisposable> LockOpenAsync(OpenReview review, CancellationToken cancellationToken)
    {
        var handle = await review.LockAsync(cancellationToken);
        if (review.State.Closed)
        {
            handle.Dispose();
            throw ReviewRequestException.NotOpen(review);
        }

        return handle;
    }

    /// <summary>The saved thread; for a fetched Azure DevOps thread, its local entry, added on first use.</summary>
    private ReviewThread FindThread(OpenReview review, string threadId)
    {
        if (review.State.Threads.FirstOrDefault(thread => thread.Id == threadId) is { } found)
        {
            return found;
        }

        if (ThreadViews.ParseAdoId(threadId) is not { } adoThreadId || review.AzureDevOps.Current.Find(adoThreadId) is null)
        {
            throw ReviewRequestException.NotFound("thread-not-found", $"Thread {threadId} does not exist in review {review.Id}.");
        }

        var local = new ReviewThread
        {
            Id = ThreadViews.AdoId(adoThreadId),
            Source = ReviewThread.AzureDevOpsSource,
            AdoThreadId = adoThreadId,
            CreatedAt = Now(),
        };
        review.State.Threads.Add(local);
        return local;
    }

    private static (ReviewThread Thread, ReviewComment Comment) FindDraft(OpenReview review, string commentId)
    {
        if (IsAzureDevOpsComment(review.AzureDevOps.Current, commentId))
        {
            throw ReviewRequestException.Conflict("not-a-draft", "Azure DevOps comments cannot be changed or deleted.");
        }

        foreach (var thread in review.State.Threads)
        {
            if (thread.Comments.FirstOrDefault(comment => comment.Id == commentId) is { } comment)
            {
                return comment.State == CommentState.Draft
                    ? (thread, comment)
                    : throw ReviewRequestException.Conflict("not-a-draft", "Only drafts can be changed or deleted.");
            }
        }

        throw ReviewRequestException.NotFound("comment-not-found", $"Comment {commentId} does not exist in review {review.Id}.");
    }

    private static bool IsAzureDevOpsComment(PullRequestSnapshot pullRequest, string commentId) =>
        commentId.StartsWith("ado_", StringComparison.Ordinal)
        && pullRequest.Placed.Any(placed => placed.Thread.Comments.Any(
            comment => commentId == ThreadViews.AdoCommentId(placed.Thread.Id, comment.Id)));

    private static string ValidBody(string? body) =>
        string.IsNullOrWhiteSpace(body) || body.Length > MaxBodyLength
            ? throw ReviewRequestException.Invalid("invalid-body", $"The text must not be blank or longer than {MaxBodyLength} characters.")
            : body;

    private static string NextBatchId(ReviewState state) => $"b_{state.Batches.Count + 1:D4}";

    private static ReviewComment Draft(string body, string head, DateTime now) => new()
    {
        Id = NewId("c_"),
        Author = CommentAuthor.Developer,
        Body = body,
        State = CommentState.Draft,
        Commit = head,
        CreatedAt = now,
        UpdatedAt = now,
    };

    private static ReviewRequestException StepAnswered() =>
        ReviewRequestException.Conflict("step-answered", "This step already has a thread; reply in it.");

    /// <summary>A thread on lines of <paramref name="content"/>, anchored to the code on them.</summary>
    /// <exception cref="ReviewRequestException">The lines are not in the content.</exception>
    private async Task<ReviewThread> NewThreadAsync(
        OpenReview review,
        string file,
        ReviewSide side,
        SideBlob content,
        int startLine,
        int endLine,
        List<ReviewComment> comments,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var code = await content.CodeAsync(git, review.Snapshot.RepoRoot, startLine, endLine, cancellationToken);
        return new ReviewThread
        {
            Id = NewId("t_"),
            File = file,
            Side = side,
            Anchor = new ThreadAnchor
            {
                Commit = content.Commit,
                File = content.Path,
                StartLine = startLine,
                EndLine = endLine,
                Code = code,
                WorkingTree = content.WorkingTree,
            },
            Position = new ThreadPosition
            {
                Commit = content.Commit,
                File = content.Path,
                StartLine = startLine,
                EndLine = endLine,
                Blob = side == ReviewSide.Head ? content.Blob : null,
                WorkingTree = content.WorkingTree,
            },
            CreatedAt = now,
            Comments = comments,
        };
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private void Publish(OpenReview review, string reason) => events.Publish(new ThreadsUpdated(review.Id, reason));
}
