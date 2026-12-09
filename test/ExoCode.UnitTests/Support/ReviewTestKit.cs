using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ExoCode.Cli;
using ExoCode.Git;
using ExoCode.Reviews;
using NSubstitute;

namespace ExoCode.UnitTests.Support;

/// <summary>Shortcuts for building reviews over test repos.</summary>
public static class ReviewTestKit
{
    public static readonly GitReader RepoReader = new(new GitRunner());

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<ReviewSnapshot> SnapshotAsync(TestRepo repo, string branch, string? baseBranch = null)
    {
        var location = await RepoReader.LocateAsync(repo.Root, Ct);
        return await new ReviewBuilder(RepoReader).OpenAsync(new ReviewTarget(location, branch, baseBranch), ReviewMode.Committed, Ct);
    }

    /// <summary>The ExoCode services, with a stand-in web server that reports a fixed address.</summary>
    public static ServiceProvider Services(int port = 5173, Action<IServiceCollection>? configure = null)
    {
        var server = Substitute.For<IReviewServer>();
        server.ReviewUrl(Arg.Any<string>())
            .Returns(call => new Uri($"http://127.0.0.1:{port}/reviews/{call.Arg<string>()}?token=test"));
        server.Port.Returns(port);
        server.Token.Returns("test");

        // File events would rebuild reviews behind a test's back; the watcher tests turn them on.
        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddStandardErrorLogging().SetMinimumLevel(LogLevel.Warning))
            .AddExoCode()
            .AddSingleton(new ReviewRegistryOptions(WatchWorkingTree: false))
            .AddSingleton(server)
            .AddSingleton(Substitute.For<IBrowserLauncher>())
            .AddSingleton(Substitute.For<IFolderOpener>());
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }

    /// <summary>A repo on <c>main</c> with a few files, and a <c>feature</c> branch cut from it and checked out.</summary>
    public static TestRepo RepoWithFeatureBranch(TempFolder temp)
    {
        var repo = TestRepo.Init(temp.Combine("repo"));
        repo.Write("README.md", "# Readme\n").Write("src/a.cs", "class A {}\n").Write("src/b.cs", "class B {}\n").Commit("initial");
        repo.Git("checkout", "--quiet", "-b", "feature");
        return repo;
    }
}
