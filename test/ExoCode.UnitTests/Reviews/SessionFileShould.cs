using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ExoCode.Cli;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using NSubstitute;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class SessionFileShould : IDisposable
{
    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task BeWrittenInTheGitFolder_WhenAReviewOpens()
    {
        var repo = RepoWithFeatureBranch(temp);
        await using var services = Services(port: 5180);
        var registry = services.GetRequiredService<ReviewRegistry>();

        var opened = await registry.OpenAsync(repo.Root, null, null, Ct);

        var path = Path.Combine(repo.Root, ".git", "exocode", "feature.server.json");
        var info = SessionFile.Read(path).ShouldNotBeNull();
        info.Version.ShouldBe(1);
        info.Pid.ShouldBe(Environment.ProcessId);
        info.Port.ShouldBe(5180);
        info.Token.ShouldBe("test");
        info.ReviewId.ShouldBe(opened.Id);
        info.ProcessRunning().ShouldBeTrue();
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(path).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Fact]
    public async Task BeDeleted_WhenTheReviewCloses()
    {
        var repo = RepoWithFeatureBranch(temp);
        await using var services = Services();
        var registry = services.GetRequiredService<ReviewRegistry>();
        var review = registry.Find((await registry.OpenAsync(repo.Root, null, null, Ct)).Id)!;

        await registry.CloseAsync(review, Ct);

        File.Exists(Path.Combine(repo.Root, ".git", "exocode", "feature.server.json")).ShouldBeFalse();
    }

    [Fact]
    public async Task BeDeleted_WhenTheServerStops()
    {
        var repo = RepoWithFeatureBranch(temp);
        var server = Substitute.For<IReviewServer>();
        server.Port.Returns(5181);
        server.Token.Returns("test");
        server.ReviewUrl(Arg.Any<string>()).Returns(new Uri("http://127.0.0.1:5181/reviews/x?token=test"));
        using var host = ExoCodeServices.BuildHost(services => services
            .AddSingleton(server)
            .AddSingleton(Substitute.For<IBrowserLauncher>())
            .AddSingleton(new ReviewRegistryOptions(WatchWorkingTree: false)));
        await host.StartAsync(Ct);
        await host.Services.GetRequiredService<ReviewRegistry>().OpenAsync(repo.Root, null, null, Ct);
        var path = Path.Combine(repo.Root, ".git", "exocode", "feature.server.json");
        var writtenWhileRunning = File.Exists(path);

        await host.StopAsync(Ct);

        writtenWhileRunning.ShouldBeTrue();
        File.Exists(path).ShouldBeFalse();
    }

    [Fact]
    public void LeaveAFileFromAnotherProcessAlone()
    {
        var path = temp.Combine("exocode/feature.server.json");
        SessionFile.Write(path, new SessionInfo(1, Environment.ProcessId + 1, 1, "t", "review", DateTime.UtcNow));

        SessionFile.Delete(path, "review");

        File.Exists(path).ShouldBeTrue();
    }

    [Fact]
    public void SayTheProcessRuns_WhenAnotherProcessWroteTheFileAndStillRuns()
    {
        using var other = new OtherProcess();

        new SessionInfo(1, other.Pid, 1, "t", "review", DateTime.UtcNow).ProcessRunning().ShouldBeTrue();
    }

    [Fact]
    public void SayTheProcessIsGone_WhenItsPidBelongsToAProcessStartedAfterTheFile()
    {
        using var other = new OtherProcess();

        new SessionInfo(1, other.Pid, 1, "t", "review", DateTime.UtcNow.AddHours(-1)).ProcessRunning().ShouldBeFalse();
    }

    [Fact]
    public void SayTheProcessIsGone_WhenItsPidHasExited()
    {
        var info = new SessionInfo(1, ExitedPid(), 1, "t", "review", DateTime.UtcNow);

        info.ProcessRunning().ShouldBeFalse();
    }

    [Fact]
    public async Task BeFoundByReviewId()
    {
        var repo = RepoWithFeatureBranch(temp);
        await using var services = Services();
        var opened = await services.GetRequiredService<ReviewRegistry>().OpenAsync(repo.Root, null, null, Ct);
        var location = await services.GetRequiredService<GitReader>().LocateAsync(repo.Root, Ct);

        var found = SessionFile.FindByReview(location.GitDir, opened.Id);

        found.ShouldNotBeNull();
        Path.GetFileName(found).ShouldBe("feature.server.json");
        SessionFile.FindByReview(location.GitDir, "000000000000").ShouldBeNull();
    }

    /// <summary>The pid of a process that has already ended.</summary>
    internal static int ExitedPid()
    {
        using var process = Process.Start(new ProcessStartInfo("git", "--version")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        })!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.Id;
    }
}
