using Microsoft.Extensions.DependencyInjection;
using ExoCode.AzureDevOps;
using ExoCode.Mcp;
using ExoCode.UnitTests.Support;
using ModelContextProtocol;
using static ExoCode.UnitTests.Support.FakeAzureDevOpsReader;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Mcp;

public sealed class AzureDevOpsToolsShould : IAsyncLifetime
{
    private static readonly IProgress<ProgressNotificationValue> NoProgress = new Progress<ProgressNotificationValue>();

    private AzureDevOpsFixture fixture = null!;

    private ReviewTools Tools => ActivatorUtilities.CreateInstance<ReviewTools>(fixture.Comments.Services);

    private string Root => fixture.Comments.Repo.Root;

    private string Head => fixture.Review.Snapshot.Head;

    public async ValueTask InitializeAsync() => fixture = await AzureDevOpsFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReturnThePullRequestLink_FromOpenReview()
    {
        // Act
        var result = await Tools.OpenReviewAsync(Root, cancellationToken: Ct);

        // Assert
        result.PullRequest.ShouldBe(new PullRequestInfo(111709, PullRequest.Title, PullRequest.Url));
        result.AzureDevOps.ShouldBe(new AzureDevOpsInfo("ok", null));
    }

    [Fact]
    public async Task TellTheAgentToLogIn_WhenAzIsNotLoggedIn()
    {
        // Arrange
        await fixture.FetchAsync();
        fixture.Reader.LookupState = AzureDevOpsState.NotLoggedIn;

        // Act
        var result = await Tools.OpenReviewAsync(Root, cancellationToken: Ct);

        // Assert
        result.AzureDevOps.ShouldBe(new AzureDevOpsInfo("not-logged-in", "Run az login to read from Azure DevOps."));
    }

    [Fact]
    public async Task FetchTheThreadsAgain_OnRefreshReview()
    {
        // Arrange
        await fixture.FetchAsync();
        var reads = fixture.Reader.ThreadReads;
        fixture.Reader.Threads = [Thread(9, "src/a.cs", 40, Head)];

        // Act
        var result = await Tools.RefreshReviewAsync(fixture.Review.Id, Ct);

        // Assert
        fixture.Reader.ThreadReads.ShouldBe(reads + 1);
        result.PullRequest.ShouldNotBeNull().Id.ShouldBe(111709);
        result.AzureDevOps.State.ShouldBe("ok");
        (await fixture.ThreadsAsync()).Select(thread => thread.Id).ShouldBe(["ado_9"]);
    }

    [Fact]
    public async Task ReplyToAnAzureDevOpsThread_AndCountItInTheStatus()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head), Thread(10, null, null, null, status: AzureDevOpsThreadStatus.Fixed));

        // Act
        var reply = await Tools.ReplyToCommentAsync(fixture.Review.Id, "ado_9", "Renamed it.", cancellationToken: Ct);
        var status = await Tools.GetReviewStatusAsync(fixture.Review.Id, Ct);

        // Assert
        reply.ThreadId.ShouldBe("ado_9");
        status.AzureDevOpsThreads.ShouldBe(2);
        status.OpenThreads.ShouldBe(1);
        status.ResolvedThreads.ShouldBe(1);
        (await fixture.ThreadAsync("ado_9")).Comments[^1].Author.Kind.ShouldBe("agent");
    }

    [Fact]
    public async Task HandTheDevelopersReplyToTheAgent_WithTheDiscussionAddress()
    {
        // Arrange
        await fixture.FetchAsync(Thread(9, "src/a.cs", 40, Head));
        await fixture.Comments.Comments.AddDraftReplyAsync(fixture.Review, "ado_9", "Agent, please do this", Ct);
        await fixture.Comments.Comments.SendAsync(fixture.Review, Ct);

        // Act
        var result = await Tools.WaitForFeedbackAsync(fixture.Review.Id, NoProgress, 5, Ct);

        // Assert
        var comment = result.Comments.ShouldNotBeNull().Single();
        comment.ThreadUrl.ShouldBe($"{PullRequest.Url}?discussionId=9");
        comment.ReplyTo!.Source.ShouldBe("azure-devops");
    }
}
