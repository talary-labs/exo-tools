using Microsoft.Extensions.DependencyInjection;
using ExoCode.AzureDevOps;
using ExoCode.Reviews;
using ExoCode.UnitTests.AzureDevOps;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.FakeAzureDevOpsReader;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class PullRequestSyncShould : IAsyncLifetime
{
    private AzureDevOpsFixture fixture = null!;

    private OpenReview Review => fixture.Review;

    private string Head => Review.Snapshot.Head;

    public async ValueTask InitializeAsync() => fixture = await AzureDevOpsFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public void LinkThePullRequest_WhenTheReviewOpens()
    {
        // Assert
        fixture.Current.PullRequest.ShouldBe(PullRequest);
        fixture.Reader.Lookups.ShouldBe(1);
    }

    [Fact]
    public async Task LoadTheThreadsInTheBackground_AndAnnounceWhenTheyAreIn()
    {
        // Arrange
        await fixture.FetchAsync();
        using var subscription = fixture.Comments.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);
        fixture.Reader.Threads = [Thread(1015017, "src/a.cs", 40, Head)];

        // Act
        await fixture.Sync.Start(Review).Completed.WaitAsync(Ct);

        // Assert
        fixture.Current.State.ShouldBe(AzureDevOpsState.Ok);
        fixture.Current.Loading.ShouldBeFalse();
        fixture.Current.FetchedAt.ShouldNotBeNull();
        fixture.Current.Iteration.ShouldBe(fixture.Reader.Iteration);
        Events(subscription).ShouldBe(
        [
            new AzureDevOpsUpdated(Review.Id, "ok", true),
            new AzureDevOpsUpdated(Review.Id, "ok", false),
            new ThreadsUpdated(Review.Id, "azure-devops"),
        ]);
        (await fixture.ThreadAsync("ado_1015017")).StartLine.ShouldBe(40);
    }

    [Fact]
    public async Task JoinTheRunningFetch_InsteadOfStartingASecond()
    {
        // Arrange
        await fixture.FetchAsync();
        var reads = fixture.Reader.ThreadReads;
        fixture.Reader.Gate = new TaskCompletionSource();

        // Act
        var first = fixture.Sync.Start(Review);
        var second = fixture.Sync.Start(Review);
        fixture.Reader.Gate.SetResult();
        await first.Completed.WaitAsync(Ct);

        // Assert
        second.ShouldBeSameAs(first);
        fixture.Reader.ThreadReads.ShouldBe(reads + 1);
    }

    [Fact]
    public async Task KeepTheEarlierThreads_WhenALaterFetchFails()
    {
        // Arrange
        await fixture.FetchAsync(Thread(7, "src/a.cs", 40, Head));
        fixture.Reader.LookupState = AzureDevOpsState.Error;

        // Act
        await fixture.FetchAsync();

        // Assert
        fixture.Current.State.ShouldBe(AzureDevOpsState.Error);
        fixture.Current.Message.ShouldBe("Azure DevOps did not answer within 30 seconds.");
        fixture.Current.PullRequest.ShouldBe(PullRequest);
        (await fixture.ThreadsAsync()).Select(thread => thread.Id).ShouldBe(["ado_7"]);
    }

    [Theory]
    [InlineData(AzureDevOpsState.NotAzureDevOps, "not-azure-devops")]
    [InlineData(AzureDevOpsState.AzMissing, "az-missing")]
    [InlineData(AzureDevOpsState.ExtensionMissing, "extension-missing")]
    [InlineData(AzureDevOpsState.NotLoggedIn, "not-logged-in")]
    [InlineData(AzureDevOpsState.NoPullRequest, "no-pull-request")]
    [InlineData(AzureDevOpsState.Error, "error")]
    public async Task ReportWhyThereAreNoPullRequestThreads_AndKeepTheReviewWorking(AzureDevOpsState state, string contractValue)
    {
        // Arrange
        await using var services = Services(configure: collection =>
            collection.AddSingleton<IAzureDevOpsReader>(new FakeAzureDevOpsReader { LookupState = state }));
        using var temp = new TempFolder();
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { }\n").Commit();
        var registry = services.GetRequiredService<ReviewRegistry>();

        // Act
        var opened = await registry.OpenAsync(repo.Root, null, null, Ct);
        var review = registry.Find(opened.Id)!;
        await services.GetRequiredService<PullRequestSync>().Start(review).Completed.WaitAsync(Ct);

        // Assert
        review.Snapshot.Files.Count.ShouldBe(1);
        var current = review.AzureDevOps.Current;
        current.State.ToContractValue().ShouldBe(contractValue);
        current.PullRequest.ShouldBeNull();
        current.Placed.ShouldBeEmpty();
        current.Message.ShouldBe(state == AzureDevOpsState.NotAzureDevOps ? null : MessageOf(state));
    }

    [Fact]
    public async Task MoveTheFetchedThreadsOnANewLocalCommit_WithoutCallingAzureDevOps()
    {
        // Arrange
        await fixture.FetchAsync(Thread(7, "src/a.cs", 40, Head));
        var lookups = fixture.Reader.Lookups;
        var reads = fixture.Reader.ThreadReads;
        using var subscription = fixture.Comments.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        // Act
        fixture.Comments.Repo.Write("src/a.cs", CommentFixture.Lines(62, number => number switch
        {
            1 => "changed 1",
            2 or 3 => "inserted",
            _ => $"line {number - 2}",
        })).Commit();
        await fixture.Comments.Registry.RefreshAsync(Ct);

        // Assert
        fixture.Reader.Lookups.ShouldBe(lookups);
        fixture.Reader.ThreadReads.ShouldBe(reads);
        (await fixture.ThreadAsync("ado_7")).StartLine.ShouldBe(42);
        Events(subscription).ShouldContain(new ThreadsUpdated(Review.Id, "reanchored"));
    }

    [Fact]
    public async Task ShowTheRecordedCommentThreadsOnly_ForPullRequest111709()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-111709.json"));

        // Act
        await fixture.FetchAsync([.. AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-111709.json"), iterations, PullRequest.Url)]);

        // Assert
        (await fixture.ThreadsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task ShowTheRecordedThreadsOfPullRequest110096_InTheOverview_WhenTheirCommitsAreNotLocal()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));
        var url = Fixtures.Inspection.PullRequestUrl(110096);

        // Act
        await fixture.FetchAsync([.. AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, url)]);
        var threads = await fixture.ThreadsAsync();

        // Assert
        threads.Count.ShouldBe(11);
        threads.ShouldAllBe(thread => thread.Source == "azure-devops" && thread.Overview && thread.Id == $"ado_{thread.AdoThreadId}");
        var fixedThread = threads.Single(thread => thread.Id == "ado_1014965");
        fixedThread.AdoStatus.ShouldBe("fixed");
        fixedThread.Url.ShouldBe($"{url}?discussionId=1014965");
        fixedThread.Outdated.ShouldBeTrue();
        fixedThread.StartLine.ShouldBeNull();
        fixedThread.Anchor.ShouldNotBeNull().StartLine.ShouldBe(59);
        fixedThread.Anchor.Code.ShouldBeNull();
        var comments = threads.SelectMany(thread => thread.Comments).ToList();
        comments.ShouldAllBe(comment => comment.State == "published" && comment.Author.Kind == "azure-devops");
        comments.First(comment => comment.Author.Name == "Alex Reviewer").Author.IsBot.ShouldBe(false);
        comments.First(comment => comment.Author.Name == "Project Collection Build Service (contoso)").Author.IsBot.ShouldBe(true);
    }

    [Fact]
    public async Task SendTheDevelopersReplyToTheAgent_WithTheAzureDevOpsCommentItAnswers()
    {
        // Arrange
        await fixture.FetchAsync(Thread(1015017, "src/a.cs", 40, Head, endLine: 41));
        await fixture.Comments.Comments.AddDraftReplyAsync(Review, "ado_1015017", "Agent, please do this", Ct);

        // Act
        await fixture.Comments.Comments.SendAsync(Review, Ct);
        var result = await Waiter.WaitAsync(Review, TimeSpan.FromSeconds(5), null, Ct);

        // Assert
        var feedback = result.Comments.ShouldNotBeNull().Single();
        feedback.ThreadId.ShouldBe("ado_1015017");
        feedback.File.ShouldBe("src/a.cs");
        feedback.Side.ShouldBe("head");
        feedback.Lines.ShouldBe([40, 41]);
        feedback.Commit.ShouldBe(Head);
        feedback.Code.ShouldBe("line 40\nline 41");
        feedback.Body.ShouldBe("Agent, please do this");
        feedback.Outdated.ShouldBeFalse();
        feedback.ReplyTo.ShouldBe(new ReplyTo("azure-devops", "Alex Reviewer", "Name this after what it checks"));
        feedback.ThreadUrl.ShouldBe($"{PullRequest.Url}?discussionId=1015017");
    }

    [Fact]
    public async Task SendAReplyOnAThreadWithoutAFile_WithoutALocation()
    {
        // Arrange
        await fixture.FetchAsync(Thread(5, null, null, null, body: "Please split this pull request"));
        await fixture.Comments.Comments.AddDraftReplyAsync(Review, "ado_5", "Split it", Ct);

        // Act
        await fixture.Comments.Comments.SendAsync(Review, Ct);
        var result = await Waiter.WaitAsync(Review, TimeSpan.FromSeconds(5), null, Ct);

        // Assert
        var feedback = result.Comments.ShouldNotBeNull().Single();
        feedback.File.ShouldBeNull();
        feedback.Side.ShouldBeNull();
        feedback.Lines.ShouldBeNull();
        feedback.Commit.ShouldBeNull();
        feedback.Code.ShouldBeNull();
        feedback.ReplyTo.ShouldBe(new ReplyTo("azure-devops", "Alex Reviewer", "Please split this pull request"));
    }

    [Fact]
    public async Task SendTheReportedLocation_WhenTheThreadIsOutdated()
    {
        // Arrange
        var iterationCommit = Head;
        fixture.Comments.Repo.Write("src/a.cs", CommentFixture.Lines(60, number => number == 40 ? "changed" : number == 1 ? "changed 1" : $"line {number}")).Commit();
        await fixture.Comments.Registry.RefreshAsync(Ct);
        await fixture.FetchAsync(Thread(8, "src/a.cs", 40, iterationCommit));
        await fixture.Comments.Comments.AddDraftReplyAsync(Review, "ado_8", "Check this again", Ct);

        // Act
        await fixture.Comments.Comments.SendAsync(Review, Ct);
        var result = await Waiter.WaitAsync(Review, TimeSpan.FromSeconds(5), null, Ct);

        // Assert
        var thread = await fixture.ThreadAsync("ado_8");
        thread.Outdated.ShouldBeTrue();
        thread.Overview.ShouldBeTrue();
        var feedback = result.Comments.ShouldNotBeNull().Single();
        feedback.Outdated.ShouldBeTrue();
        feedback.File.ShouldBe("src/a.cs");
        feedback.Lines.ShouldBe([40, 40]);
        feedback.Commit.ShouldBe(iterationCommit);
        feedback.Code.ShouldBe("line 40");
    }

    [Fact]
    public async Task KeepTheAgentsReplyLocal()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head));

        // Act
        var reply = await fixture.Comments.Comments.AgentReplyAsync(Review, "ado_9", "Renamed it.", null, Ct);

        // Assert
        reply.ThreadId.ShouldBe("ado_9");
        var thread = await fixture.ThreadAsync("ado_9");
        thread.Comments.Select(comment => (comment.Author.Kind, comment.State)).ShouldBe([("azure-devops", "published"), ("agent", "sent")]);
        var saved = (await fixture.Comments.StateAsync()).Threads.Single(candidate => candidate.Id == "ado_9");
        saved.Source.ShouldBe("azure-devops");
        saved.AdoThreadId.ShouldBe(9);
        saved.Comments.Single().Body.ShouldBe("Renamed it.");
    }

    [Fact]
    public async Task DismissAThreadClosedInAzureDevOps()
    {
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head, status: AzureDevOpsThreadStatus.Closed));
        await fixture.Comments.Comments.AgentReplyAsync(Review, "ado_9", "Kept by design.", null, Ct);

        await fixture.Comments.Comments.DismissThreadAsync(Review, "ado_9", Ct);

        (await fixture.ThreadAsync("ado_9")).Dismissed.ShouldBeTrue();
    }

    [Fact]
    public async Task KeepLocalReplies_WhenTheThreadsAreFetchedAgain()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head));
        await fixture.Comments.Comments.AddDraftReplyAsync(Review, "ado_9", "Agent, please do this", Ct);

        // Act
        await fixture.FetchAsync();

        // Assert
        (await fixture.ThreadAsync("ado_9")).Comments.Select(comment => comment.Body)
            .ShouldBe(["Name this after what it checks", "Agent, please do this"]);
        File.ReadAllText(new ReviewStateStore(Review.Target.Location.GitDir, "feature", NullLogger()).FilePath)
            .ShouldNotContain("Name this after what it checks");
    }

    [Fact]
    public async Task ShowAThreadWithLocalComments_WhenAzureDevOpsNoLongerReturnsIt()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head));
        await fixture.Comments.Comments.AddDraftReplyAsync(Review, "ado_9", "Agent, please do this", Ct);

        // Act
        await fixture.FetchAsync([]);

        // Assert
        var thread = await fixture.ThreadAsync("ado_9");
        thread.Notice.ShouldBe(ThreadView.NoLongerInPullRequest);
        thread.Outdated.ShouldBeTrue();
        thread.Overview.ShouldBeTrue();
        thread.Url.ShouldBe($"{PullRequest.Url}?discussionId=9");
        thread.Comments.Select(comment => comment.Body).ShouldBe(["Agent, please do this"]);
    }

    [Fact]
    public async Task ResolveAnAzureDevOpsThreadLocally_WithoutChangingItsStatus()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head));

        // Act
        await fixture.Comments.Comments.SetResolvedAsync(Review, "ado_9", true, Ct);

        // Assert
        var thread = await fixture.ThreadAsync("ado_9");
        thread.Resolved.ShouldBeTrue();
        thread.AdoStatus.ShouldBe("active");
    }

    [Theory]
    [InlineData(AzureDevOpsThreadStatus.Active, "active", true)]
    [InlineData(AzureDevOpsThreadStatus.Pending, "pending", true)]
    [InlineData(AzureDevOpsThreadStatus.Fixed, "fixed", false)]
    [InlineData(AzureDevOpsThreadStatus.WontFix, "wontFix", false)]
    [InlineData(AzureDevOpsThreadStatus.Closed, "closed", false)]
    [InlineData(AzureDevOpsThreadStatus.ByDesign, "byDesign", false)]
    public async Task ShowTheAzureDevOpsStatus_AndCountOnlyActiveAndPendingThreadsAsOpen(
        AzureDevOpsThreadStatus status, string expected, bool open)
    {
        // Act
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head, status: status));

        // Assert
        var thread = await fixture.ThreadAsync("ado_9");
        thread.AdoStatus.ShouldBe(expected);
        thread.Open.ShouldBe(open);
    }

    [Fact]
    public async Task RefuseToEditOrDeleteAnAzureDevOpsComment()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head));

        // Act
        var edit = await Should.ThrowAsync<ReviewRequestException>(
            fixture.Comments.Comments.EditDraftAsync(Review, "ado_9_1", "x", Ct));
        var delete = await Should.ThrowAsync<ReviewRequestException>(
            fixture.Comments.Comments.DeleteDraftAsync(Review, "ado_9_1", Ct));

        // Assert
        edit.Code.ShouldBe("not-a-draft");
        delete.Code.ShouldBe("not-a-draft");
    }

    [Fact]
    public async Task RefuseAReplyToAnUnknownAzureDevOpsThread()
    {
        // Act
        var refused = await Should.ThrowAsync<ReviewRequestException>(
            fixture.Comments.Comments.AddDraftReplyAsync(Review, "ado_404", "x", Ct));

        // Assert
        refused.Kind.ShouldBe(ReviewErrorKind.NotFound);
    }

    private FeedbackWaiter Waiter => fixture.Comments.Services.GetRequiredService<FeedbackWaiter>();

    private static Microsoft.Extensions.Logging.ILogger NullLogger() => Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    private static List<ReviewEvent> Events(ReviewEvents.Subscription subscription)
    {
        List<ReviewEvent> received = [];
        while (subscription.Reader.TryRead(out var update))
        {
            received.Add(update);
        }

        return received;
    }
}
