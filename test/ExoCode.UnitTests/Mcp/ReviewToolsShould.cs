using Microsoft.Extensions.DependencyInjection;
using ExoCode.Cli;
using ExoCode.Mcp;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ModelContextProtocol;
using NSubstitute;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Mcp;

public sealed class ReviewToolsShould : IDisposable
{
    private static readonly IProgress<ProgressNotificationValue> NoProgress = new Progress<ProgressNotificationValue>();

    private readonly TempFolder temp = new();
    private readonly ServiceProvider services = Services();

    private ReviewTools Tools => ActivatorUtilities.CreateInstance<ReviewTools>(services);

    private IBrowserLauncher Browser => services.GetRequiredService<IBrowserLauncher>();

    private ReviewComments Comments => services.GetRequiredService<ReviewComments>();

    public void Dispose()
    {
        services.Dispose();
        temp.Dispose();
    }

    [Fact]
    public async Task OpenTheCheckedOutBranch_AndLaunchTheBrowser()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Write("src/c.cs", "class C {}\n").Commit();

        var result = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        result.Branch.ShouldBe("feature");
        result.Base.ShouldBe("main");
        result.Head.ShouldBe(repo.Head());
        result.FileCount.ShouldBe(2);
        result.OpenThreads.ShouldBe(0);
        result.PullRequest.ShouldBeNull();
        result.Url.ShouldBe($"http://127.0.0.1:5173/reviews/{result.ReviewId}?token=test");
        result.BrowserOpened.ShouldBeTrue();
        Browser.Received(1).Open(new Uri(result.Url));
    }

    [Fact]
    public async Task ReturnTheSameReviewWithoutASecondTab_WhenThePageIsConnected()
    {
        var repo = RepoWithFeatureBranch(temp);
        var first = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(first.ReviewId)!;
        await Comments.CreateThreadAsync(review, new NewThread("README.md", "head", 1, 1, "x"), Ct);
        using var page = services.GetRequiredService<ReviewEvents>().Subscribe(first.ReviewId);

        var second = await Tools.OpenReviewAsync(repo.Root, "feature", cancellationToken: Ct);

        second.ReviewId.ShouldBe(first.ReviewId);
        second.BrowserOpened.ShouldBeFalse();
        second.OpenThreads.ShouldBe(1);
        Browser.Received(1).Open(Arg.Any<Uri>());
        services.GetRequiredService<ReviewRegistry>().Find(first.ReviewId).ShouldBeSameAs(review);
    }

    [Fact]
    public async Task SwitchTheOpenPageToAnotherReview_InsteadOfOpeningASecondTab()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("branch", "other", "feature");
        var first = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        using var page = services.GetRequiredService<ReviewEvents>().Subscribe(first.ReviewId);

        var second = await Tools.OpenReviewAsync(repo.Root, "other", cancellationToken: Ct);

        second.ReviewId.ShouldNotBe(first.ReviewId);
        second.BrowserOpened.ShouldBeFalse();
        second.PageOpen.ShouldBeTrue();
        Browser.Received(1).Open(Arg.Any<Uri>());
        page.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBe(new ReviewOpened(first.ReviewId, second.ReviewId));
    }

    [Fact]
    public async Task TellTheAgentToAskTheDeveloper_WhenAnotherSessionHasTheBranchOpen()
    {
        var repo = RepoWithFeatureBranch(temp);
        var location = await services.GetRequiredService<ExoCode.Git.GitReader>().LocateAsync(repo.Root, Ct);
        using var other = new OtherProcess();
        other.Holds(SessionFile.PathFor(location.GitDir, "feature"), ReviewId.For(location.Root, "feature"));

        var refused = await Should.ThrowAsync<McpException>(() => Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct));
        var taken = await Tools.OpenReviewAsync(repo.Root, takeOver: true, cancellationToken: Ct);

        refused.Message.ShouldContain("open in another ExoCode session");
        refused.Message.ShouldContain("Ask the developer");
        refused.Message.ShouldContain("takeOver: true");
        taken.ReviewId.ShouldBe(ReviewId.For(location.Root, "feature"));
    }

    [Fact]
    public async Task SayWhatWentWrong_WhenTheOpenFailsUnexpectedly()
    {
        var repo = RepoWithFeatureBranch(temp);
        await using var failing = Services(configure: services => services.AddSingleton(
            new ReviewRegistryOptions(WatchWorkingTree: false, SessionRunning: _ => throw new InvalidOperationException("the disk is gone"))));
        var location = await failing.GetRequiredService<ExoCode.Git.GitReader>().LocateAsync(repo.Root, Ct);
        using var other = new OtherProcess();
        other.Holds(SessionFile.PathFor(location.GitDir, "feature"), ReviewId.For(location.Root, "feature"));
        var tools = ActivatorUtilities.CreateInstance<ReviewTools>(failing);

        var failed = await Should.ThrowAsync<McpException>(() => tools.OpenReviewAsync(repo.Root, cancellationToken: Ct));

        failed.Message.ShouldContain("the disk is gone");
        failed.Message.ShouldContain("InvalidOperationException");
    }

    [Fact]
    public async Task OpenInWorkingTreeMode_AndReturnTheWatchCommand_WhenNoModeIsGiven()
    {
        var repo = RepoWithFeatureBranch(temp);

        var result = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var root = services.GetRequiredService<ReviewRegistry>().Find(result.ReviewId)!.Snapshot.RepoRoot;
        result.Mode.ShouldBe(ReviewMode.WorkingTree);
        result.ModeReason.ShouldBeNull();
        result.WatchCommand.ShouldBe(FeedbackWatch.CommandFor(root, result.ReviewId));
    }

    [Fact]
    public async Task OpenInCommittedMode_WhenAsked()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/new.cs", "class New {}\n");

        var result = await Tools.OpenReviewAsync(repo.Root, mode: "committed", cancellationToken: Ct);

        result.Mode.ShouldBe(ReviewMode.Committed);
        result.FileCount.ShouldBe(0);
    }

    [Fact]
    public async Task SayWhy_WhenTheWorkingTreeIsAskedForABranchNotCheckedOut()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("checkout", "--quiet", "main");

        var result = await Tools.OpenReviewAsync(repo.Root, "feature", mode: "workingTree", cancellationToken: Ct);

        result.Mode.ShouldBe(ReviewMode.Committed);
        result.ModeReason.ShouldBe("branch-not-checked-out");
    }

    [Fact]
    public async Task Fail_WhenTheModeIsUnknown()
    {
        var repo = RepoWithFeatureBranch(temp);

        var exception = await Should.ThrowAsync<McpException>(() => Tools.OpenReviewAsync(repo.Root, mode: "staged", cancellationToken: Ct));

        exception.Message.ShouldContain("workingTree");
    }

    [Fact]
    public async Task ReturnTheModeAndWatchCommandAsCamelCaseJson()
    {
        var repo = RepoWithFeatureBranch(temp);

        var result = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var json = System.Text.Json.JsonSerializer.SerializeToElement(result, McpServerMode.JsonOptions);
        json.GetProperty("mode").GetString().ShouldBe("workingTree");
        json.GetProperty("watchCommand").GetString()!.ShouldContain(" watch --repo ");
    }

    [Fact]
    public async Task Fail_WhenTheFolderIsNotARepoOrTheBranchDoesNotExist()
    {
        var repo = RepoWithFeatureBranch(temp);

        var notARepo = await Should.ThrowAsync<McpException>(() => Tools.OpenReviewAsync(temp.Combine("missing"), cancellationToken: Ct));
        var noBranch = await Should.ThrowAsync<McpException>(() => Tools.OpenReviewAsync(repo.Root, "nope", cancellationToken: Ct));

        notARepo.Message.ShouldContain("does not exist");
        noBranch.Message.ShouldContain("Branch 'nope' does not exist");
    }

    [Fact]
    public async Task ReopenAClosedReview_WithItsComments()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        await Comments.CreateThreadAsync(review, new NewThread("README.md", "head", 1, 1, "x"), Ct);
        await Tools.CloseReviewAsync(opened.ReviewId, Ct);

        var reopened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var status = await Tools.GetReviewStatusAsync(opened.ReviewId, Ct);

        reopened.OpenThreads.ShouldBe(1);
        status.Closed.ShouldBeFalse();
        status.OpenDrafts.ShouldBe(1);
    }

    [Fact]
    public async Task WithdrawAnEarlierFinish_WhenAClosedReviewIsOpenedAgain()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        await Comments.FinishAsync(review, FinishChoices.None, Ct);
        await Tools.CloseReviewAsync(opened.ReviewId, Ct);

        await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        (await Tools.GetReviewStatusAsync(opened.ReviewId, Ct)).Finished.ShouldBeFalse();
        var waiter = services.GetRequiredService<FeedbackWaiter>();
        var reopened = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        (await waiter.PeekAsync(reopened, TimeSpan.Zero, Ct)).Status.ShouldBe("none");
    }

    [Fact]
    public async Task ReturnFeedbackFromWaitForFeedback()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        await Comments.CreateThreadAsync(review, new NewThread("README.md", "head", 1, 1, "Fix the title"), Ct);
        await Comments.SendAsync(review, Ct);

        var result = await Tools.WaitForFeedbackAsync(opened.ReviewId, NoProgress, 5, Ct);

        result.Status.ShouldBe("feedback");
        result.Comments!.ShouldHaveSingleItem().Code.ShouldBe("# Readme");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3601)]
    public async Task RefuseATimeoutOutOfRange(int timeoutSec)
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        await Should.ThrowAsync<McpException>(() => Tools.WaitForFeedbackAsync(opened.ReviewId, NoProgress, timeoutSec, Ct));
    }

    [Fact]
    public async Task ReplyToAThread_AndResolveIt()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        var thread = await Comments.CreateThreadAsync(review, new NewThread("README.md", "head", 1, 1, "x"), Ct);
        await Comments.SendAsync(review, Ct);

        var reply = await Tools.ReplyToCommentAsync(opened.ReviewId, thread.Id, "Fixed in 9c1e2f0", true, Ct);

        reply.ThreadId.ShouldBe(thread.Id);
        reply.CommentId.ShouldStartWith("c_");
        reply.Resolved.ShouldBeTrue();
    }

    [Fact]
    public async Task FailToReplyToAnUnknownThreadOrWithoutText()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var unknown = await Should.ThrowAsync<McpException>(() => Tools.ReplyToCommentAsync(opened.ReviewId, "t_0000000000", "x", null, Ct));
        var empty = await Should.ThrowAsync<McpException>(() => Tools.ReplyToCommentAsync(opened.ReviewId, "t_0000000000", "", null, Ct));

        unknown.Message.ShouldContain("does not exist");
        empty.Message.ShouldContain("no text");
    }

    [Fact]
    public async Task ListTheFilesAndThreadsThatChanged_WhenRefreshedAfterACommit()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", CommentFixture.Lines(20)).Write("src/b.cs", "class B { }\n").Write("src/gone.cs", "x\n").Commit();
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        var thread = await Comments.CreateThreadAsync(review, new NewThread("src/a.cs", "head", 5, 6, "x"), Ct);

        repo.Write("src/a.cs", CommentFixture.Lines(20, number => number == 6 ? "six" : $"line {number}"))
            .Write("src/b.cs", "class B { int y; }\n")
            .Delete("src/gone.cs")
            .Commit();
        var result = await Tools.RefreshReviewAsync(opened.ReviewId, Ct);

        result.PreviousHead.ShouldBe(opened.Head);
        result.Head.ShouldBe(repo.Head());
        result.ChangedFiles.ShouldBe([
            new ChangedFileResult("src/a.cs", "modified"),
            new ChangedFileResult("src/b.cs", "modified"),
            new ChangedFileResult("src/gone.cs", "removed-from-review"),
        ]);
        result.OutdatedThreads.ShouldBe([thread.Id]);
    }

    [Fact]
    public async Task ReportNothingNew_WhenRefreshedWithoutACommit()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var result = await Tools.RefreshReviewAsync(opened.ReviewId, Ct);

        result.Head.ShouldBe(opened.Head);
        result.PreviousHead.ShouldBe(opened.Head);
        result.ChangedFiles.ShouldBeEmpty();
        result.OutdatedThreads.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReportTheDevelopersProgress()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Write("src/b.cs", "class B { int y; }\n").Commit();
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;
        await review.SetViewedAsync("src/a.cs", true, Ct);
        var sent = await Comments.CreateThreadAsync(review, new NewThread("src/a.cs", "head", 1, 1, "x"), Ct);
        await Comments.SendAsync(review, Ct);
        await Tools.WaitForFeedbackAsync(opened.ReviewId, NoProgress, 5, Ct);
        await Comments.SetResolvedAsync(review, sent.Id, true, Ct);
        await Comments.CreateThreadAsync(review, new NewThread("src/b.cs", "head", 1, 1, "y"), Ct);
        await Comments.CreateThreadAsync(review, new NewThread("src/b.cs", "head", 1, 1, "z"), Ct);

        var status = await Tools.GetReviewStatusAsync(opened.ReviewId, Ct);

        status.ShouldBe(new StatusResult(
            opened.ReviewId, "feature", opened.Head, 1, 2, 2, 1, 0, 2, 1, 0, 0, false, false, false));
    }

    [Fact]
    public async Task CloseTheReview_AndFailOtherToolsUntilItIsReopened()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        using var page = services.GetRequiredService<ReviewEvents>().Subscribe(opened.ReviewId);

        var closed = await Tools.CloseReviewAsync(opened.ReviewId, Ct);

        closed.ShouldBe(new CloseResult(opened.ReviewId, true));
        page.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBe(new ReviewClosed(opened.ReviewId));
        var expected = $"Review {opened.ReviewId} is closed. Call open_review to reopen it.";
        (await Should.ThrowAsync<McpException>(() => Tools.WaitForFeedbackAsync(opened.ReviewId, NoProgress, 5, Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => Tools.ReplyToCommentAsync(opened.ReviewId, "t_1", "x", null, Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => Tools.RefreshReviewAsync(opened.ReviewId, Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => Tools.CloseReviewAsync(opened.ReviewId, Ct))).Message.ShouldBe(expected);
        (await Tools.GetReviewStatusAsync(opened.ReviewId, Ct)).Closed.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnThePointerLinkPattern_WhenOpeningAReview()
    {
        var repo = RepoWithFeatureBranch(temp);

        var result = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        result.PointerLinkPattern.ShouldBe($"http://127.0.0.1:5173/reviews/{result.ReviewId}?file={{path}}&lines={{start}}-{{end}}&side=head");
        result.PointerLinkPattern.ShouldNotContain("token");
    }

    [Fact]
    public async Task PointAtLines_AndReturnTheirLinkAndThatNoPageIsOpen()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", string.Concat(Enumerable.Range(1, 60).Select(number => $"line {number}\n"))).Commit();
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var result = await Tools.PointAtAsync(opened.ReviewId, "src/a.cs", 40, 52, cancellationToken: Ct);

        result.ShouldBe(new PointAtResult($"http://127.0.0.1:5173/reviews/{opened.ReviewId}?file=src/a.cs&lines=40-52&side=head", false));
        opened.PageOpen.ShouldBeFalse();
        Browser.Received(1).Open(Arg.Any<Uri>());
    }

    [Fact]
    public async Task SayThePageIsOpen_WhenAReviewPageListens()
    {
        var repo = RepoWithFeatureBranch(temp);
        var first = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        using var page = services.GetRequiredService<ReviewEvents>().Subscribe(first.ReviewId);

        var again = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var pointed = await Tools.PointAtAsync(first.ReviewId, "src/b.cs", 1, cancellationToken: Ct);

        again.PageOpen.ShouldBeTrue();
        pointed.PageOpen.ShouldBeTrue();
        var json = System.Text.Json.JsonSerializer.SerializeToElement(pointed, McpServerMode.JsonOptions);
        json.EnumerateObject().Select(property => property.Name).ShouldBe(["url", "pageOpen"]);
    }

    [Fact]
    public async Task ExplainCode_AndReturnItsIdAndALinkPerStep()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var result = await Tools.ExplainAsync(
            opened.ReviewId, "Startup", "Where it starts.", [new ExplainStep("src/a.cs", 1, "Entry point."), new ExplainStep("src/b.cs", 1, "Called here.", 1, "head")], Ct);

        result.ExplanationId.ShouldStartWith("x_");
        result.PageOpen.ShouldBeFalse();
        result.Links.Count.ShouldBe(2);
        result.Links[1].ShouldEndWith("?file=src/b.cs&lines=1&side=head");
    }

    [Fact]
    public async Task RefuseToExplain_WhenTheReviewIsClosed()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        await Tools.CloseReviewAsync(opened.ReviewId, Ct);

        (await Should.ThrowAsync<McpException>(
            () => Tools.ExplainAsync(opened.ReviewId, "Startup", "Where it starts.", [new ExplainStep("src/a.cs", 1, "Entry point.")], Ct)))
            .Message.ShouldBe($"Review {opened.ReviewId} is closed. Call open_review to reopen it.");
    }

    [Fact]
    public async Task RefuseToPointAtAFileNotInTheBranch_NamingIt()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var refused = await Should.ThrowAsync<McpException>(
            () => Tools.PointAtAsync(opened.ReviewId, "src/nowhere.cs", 1, cancellationToken: Ct));

        refused.Message.ShouldContain("src/nowhere.cs");
    }

    [Fact]
    public async Task RefuseLinesPastTheEnd_NamingTheLineCount()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);

        var refused = await Should.ThrowAsync<McpException>(() => Tools.PointAtAsync(opened.ReviewId, "src/a.cs", 900, 910, cancellationToken: Ct));

        refused.Message.ShouldContain("1 lines");
    }

    [Fact]
    public async Task RefuseToPoint_WhenTheReviewIsClosedOrUnknown()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        await Tools.CloseReviewAsync(opened.ReviewId, Ct);

        (await Should.ThrowAsync<McpException>(() => Tools.PointAtAsync(opened.ReviewId, "src/a.cs", 1, cancellationToken: Ct)))
            .Message.ShouldBe($"Review {opened.ReviewId} is closed. Call open_review to reopen it.");
        (await Should.ThrowAsync<McpException>(() => Tools.PointAtAsync("000000000000", "src/a.cs", 1, cancellationToken: Ct)))
            .Message.ShouldBe("Review 000000000000 is not open in this ExoCode session. Call open_review first.");
    }

    [Fact]
    public async Task FailEveryTool_ForAReviewThisSessionDidNotOpen()
    {
        const string expected = "Review 000000000000 is not open in this ExoCode session. Call open_review first.";
        var tools = Tools;

        (await Should.ThrowAsync<McpException>(() => tools.WaitForFeedbackAsync("000000000000", NoProgress, 5, Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => tools.ReplyToCommentAsync("000000000000", "t_1", "x", null, Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => tools.RefreshReviewAsync("000000000000", Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => tools.GetReviewStatusAsync("000000000000", Ct))).Message.ShouldBe(expected);
        (await Should.ThrowAsync<McpException>(() => tools.CloseReviewAsync("000000000000", Ct))).Message.ShouldBe(expected);
    }

    [Fact]
    public async Task ReportTheHumanReviewRequest_InTheStatus()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;

        await Comments.FinishAsync(review, new FinishChoices(RequestHumanReview: true), Ct);

        var status = await Tools.GetReviewStatusAsync(opened.ReviewId, Ct);
        status.Finished.ShouldBeTrue();
        status.RequestHumanReview.ShouldBeTrue();
        status.CreatePullRequest.ShouldBeFalse();
    }

    [Fact]
    public async Task ReportTheOutcomeAndNextSteps_InTheStatus()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;

        await Comments.FinishAsync(review, new FinishChoices(Outcome: ReviewOutcome.Approve), Ct);

        var status = await Tools.GetReviewStatusAsync(opened.ReviewId, Ct);
        status.ReviewOutcome.ShouldBe(ReviewOutcome.Approve);
        status.NextSteps.ShouldNotBeNull().ShouldContain("Vote Approved");
    }

    [Fact]
    public async Task ReportThePullRequestRequest_InTheStatus()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Tools.OpenReviewAsync(repo.Root, cancellationToken: Ct);
        var review = services.GetRequiredService<ReviewRegistry>().Find(opened.ReviewId)!;

        await Comments.FinishAsync(review, new FinishChoices(CreatePullRequest: true), Ct);

        var status = await Tools.GetReviewStatusAsync(opened.ReviewId, Ct);
        status.CreatePullRequest.ShouldBeTrue();
        status.RequestHumanReview.ShouldBeFalse();
    }
}
