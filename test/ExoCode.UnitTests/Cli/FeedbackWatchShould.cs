using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Cli;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.UnitTests.Reviews;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Cli;

/// <summary>Runs <c>exocode watch</c> against a review served in memory, as the session file describes it.</summary>
public sealed class FeedbackWatchShould : IAsyncLifetime
{
    private const int Port = 5173;

    private readonly StringWriter output = new();
    private readonly StringWriter error = new();
    private CommentFixture fixture = null!;
    private WebApplication app = null!;

    private OpenReview Review => fixture.Review;

    private string Id => Review.Id;

    public async ValueTask InitializeAsync()
    {
        fixture = await CommentFixture.CreateAsync();
        var session = new ServerSession(ReviewSession.ToolName, "test", ReviewSession.ShellPaths) { Port = Port };
        app = ReviewWebApp.Build(fixture.Services, session, builder => builder.WebHost.UseTestServer(), fixture.Temp.Combine("wwwroot"));
        await app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await app.DisposeAsync();
        fixture.Dispose();
        output.Dispose();
        error.Dispose();
    }

    [Fact]
    public async Task SayHowManyCommentsAreWaitingAndEnd_WhenTheDeveloperSends()
    {
        var watch = RunAsync();
        await Task.Delay(300, Ct);
        await fixture.ThreadAsync(40, 40);
        await fixture.ThreadAsync(41, 41);

        await fixture.Comments.SendAsync(Review, Ct);
        var stopwatch = Stopwatch.StartNew();
        var exitCode = await watch.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
        exitCode.ShouldBe(0);
        output.ToString().ShouldBe(
            $"ExoCode: 2 comments waiting in review {Id}. Call wait_for_feedback with reviewId {Id}.{Environment.NewLine}");
        error.ToString().ShouldBeEmpty();
        await AssertTheBatchIsStillWaitingAsync();
    }

    [Fact]
    public async Task SayTheReviewIsFinishedAndEnd_WhenTheDeveloperFinishes()
    {
        var watch = RunAsync();
        await Task.Delay(300, Ct);

        await fixture.Comments.FinishAsync(Review, FinishChoices.None, Ct);
        var exitCode = await watch.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        exitCode.ShouldBe(0);
        output.ToString().ShouldBe(
            $"ExoCode: the developer finished review {Id}. Call wait_for_feedback with reviewId {Id}.{Environment.NewLine}");
    }

    [Fact]
    public async Task EndAtOnce_WhenFeedbackIsAlreadyWaiting()
    {
        await fixture.ThreadAsync(40, 40);
        await fixture.Comments.SendAsync(Review, Ct);

        var exitCode = await RunAsync().WaitAsync(TimeSpan.FromSeconds(5), Ct);

        exitCode.ShouldBe(0);
        output.ToString().ShouldStartWith($"ExoCode: 1 comment waiting in review {Id}.");
        await AssertTheBatchIsStillWaitingAsync();
    }

    [Fact]
    public async Task FindTheReviewById_WhenGivenOne()
    {
        await fixture.ThreadAsync(40, 40);
        await fixture.Comments.SendAsync(Review, Ct);

        var exitCode = await RunAsync(Path.Combine(fixture.Repo.Root, "src"), Id).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        exitCode.ShouldBe(0);
        output.ToString().ShouldContain(Id);
    }

    [Fact]
    public async Task SayExoCodeIsNotRunning_WhenTheServerStops()
    {
        var watch = RunAsync();
        await Task.Delay(300, Ct);

        await app.StopAsync(Ct);
        await app.DisposeAsync();
        var exitCode = await watch.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        exitCode.ShouldBe(2);
        error.ToString().Trim().ShouldBe("ExoCode is not running.");
        output.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task SayExoCodeIsNotRunning_WhenTheSessionFileIsStale()
    {
        var path = SessionPath();
        var info = SessionFile.Read(path)!;
        SessionFile.Write(path, info with { Pid = SessionFileShould.ExitedPid() });

        var exitCode = await RunAsync();

        exitCode.ShouldBe(2);
        error.ToString().Trim().ShouldBe("ExoCode is not running.");
    }

    [Fact]
    public async Task SayNoReviewIsOpen_WhenThereIsNoSessionFile()
    {
        await fixture.Registry.CloseAsync(Review, Ct);

        var exitCode = await RunAsync();

        exitCode.ShouldBe(3);
        error.ToString().Trim().ShouldBe("No ExoCode review is open for this repo.");
    }

    [Fact]
    public async Task SayNoReviewIsOpen_WhenTheReviewIdIsUnknown()
    {
        var exitCode = await RunAsync(fixture.Repo.Root, "000000000000");

        exitCode.ShouldBe(3);
    }

    [Fact]
    public void BuildTheCommandTheAgentRuns() =>
        FeedbackWatch.CommandFor("exocode", "C:\\dev\\app", "d95c7a612889").ShouldBe("exocode watch --repo \"C:/dev/app\" --review d95c7a612889");

    [Theory]
    [InlineData("C:\\Users\\dev\\.dotnet\\tools\\exocode.exe")]
    [InlineData("/Users/dev/.dotnet/tools/exocode")]
    [InlineData(null)]
    public void StartTheInstalledCommand_WhenTheToolRunsFromItsOwnExecutable(string? processPath) =>
        FeedbackWatch.LauncherFor(processPath, "C:\\any\\ExoCode.dll").ShouldBe("exocode");

    [Theory]
    [InlineData(
        "C:\\Program Files\\dotnet\\dotnet.exe",
        "C:\\Users\\dev\\.nuget\\packages\\contoso.exocode\\0.2.0\\tools/net10.0/any/ExoCode.dll",
        "dotnet \"C:/Users/dev/.nuget/packages/contoso.exocode/0.2.0/tools/net10.0/any/ExoCode.dll\"")]
    [InlineData(
        "/usr/local/share/dotnet/dotnet",
        "/Users/dev/.nuget/packages/contoso.exocode/0.2.0/tools/net10.0/any/ExoCode.dll",
        "dotnet \"/Users/dev/.nuget/packages/contoso.exocode/0.2.0/tools/net10.0/any/ExoCode.dll\"")]
    public void StartTheSameBuild_WhenDotnetRunsTheTool(string processPath, string assemblyPath, string expected) =>
        FeedbackWatch.LauncherFor(processPath, assemblyPath).ShouldBe(expected);

    private async Task AssertTheBatchIsStillWaitingAsync()
    {
        var result = await fixture.Services.GetRequiredService<FeedbackWaiter>().WaitAsync(Review, TimeSpan.FromSeconds(1), null, Ct);
        result.Status.ShouldBe("feedback");
        result.BatchId.ShouldBe("b_0001");
    }

    private string SessionPath() => Path.Combine(fixture.Repo.Root, ".git", "exocode", "feature.server.json");

    private Task<int> RunAsync(string? repo = null, string? review = null)
    {
        // Created now, because a test may stop the server before the watch asks for its handler.
        var handler = app.GetTestServer().CreateHandler();
        return new FeedbackWatch(new GitReader(new GitRunner()), () => handler)
            .RunAsync(repo ?? fixture.Repo.Root, review, output, error, Ct);
    }
}
