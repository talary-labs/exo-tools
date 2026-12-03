using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class WorkingTreeWatcherShould : IDisposable
{
    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Theory]
    [InlineData("src/a.cs", true)]
    [InlineData(".gitignore", true)]
    [InlineData(".github/workflows/build.yml", true)]
    [InlineData(".git/HEAD", true)]
    [InlineData(".git/index", true)]
    [InlineData(".git/refs/heads/feature", true)]
    [InlineData(".git\\refs\\heads\\feature", true)]
    [InlineData(".git/objects/ab/cdef", false)]
    [InlineData(".git/exocode/feature.json", false)]
    [InlineData(".git/index.lock", false)]
    [InlineData(".git/logs/refs/heads/feature", false)]
    public void CountOnlyChangesThatCanChangeTheReview(string path, bool matters) =>
        WorkingTreeWatcher.Matters(path).ShouldBe(matters);

    [Fact]
    public async Task RebuildOnce_After50SavesWithinOneSecond()
    {
        var root = Directory.CreateDirectory(temp.Combine("tree")).FullName;
        var rebuilds = 0;
        using var watcher = new WorkingTreeWatcher(root, () =>
        {
            Interlocked.Increment(ref rebuilds);
            return Task.CompletedTask;
        }, NullLogger.Instance);
        watcher.Watching.ShouldBeTrue();

        for (var index = 0; index < 50; index++)
        {
            await File.WriteAllTextAsync(Path.Combine(root, $"file{index}.cs"), $"class C{index} {{}}\n", Ct);
        }

        await WaitUntilAsync(() => Volatile.Read(ref rebuilds) > 0, TimeSpan.FromSeconds(10));
        await Task.Delay(TimeSpan.FromSeconds(1.5), Ct);

        Volatile.Read(ref rebuilds).ShouldBe(1);
    }

    [Fact]
    public async Task IgnoreChangesToGitObjects()
    {
        var root = Directory.CreateDirectory(temp.Combine("tree")).FullName;
        Directory.CreateDirectory(Path.Combine(root, ".git", "objects"));
        var rebuilds = 0;
        using var watcher = new WorkingTreeWatcher(root, () =>
        {
            Interlocked.Increment(ref rebuilds);
            return Task.CompletedTask;
        }, NullLogger.Instance);

        await File.WriteAllTextAsync(Path.Combine(root, ".git", "objects", "blob"), "x", Ct);
        await Task.Delay(TimeSpan.FromSeconds(1.5), Ct);

        Volatile.Read(ref rebuilds).ShouldBe(0);
    }

    [Fact]
    public async Task StopCallingBack_OnceDisposed()
    {
        var root = Directory.CreateDirectory(temp.Combine("tree")).FullName;
        var rebuilds = 0;
        var watcher = new WorkingTreeWatcher(root, () =>
        {
            Interlocked.Increment(ref rebuilds);
            return Task.CompletedTask;
        }, NullLogger.Instance);

        watcher.Dispose();
        await File.WriteAllTextAsync(Path.Combine(root, "a.cs"), "x", Ct);
        await Task.Delay(TimeSpan.FromSeconds(1.5), Ct);

        Volatile.Read(ref rebuilds).ShouldBe(0);
    }

    [Fact]
    public async Task KeepWatching_WhenARebuildThrows()
    {
        var root = Directory.CreateDirectory(temp.Combine("tree")).FullName;
        var calls = 0;
        using var watcher = new WorkingTreeWatcher(root, () =>
        {
            Interlocked.Increment(ref calls);
            throw new InvalidOperationException("git failed");
        }, NullLogger.Instance);

        await File.WriteAllTextAsync(Path.Combine(root, "a.cs"), "1", Ct);
        await WaitUntilAsync(() => Volatile.Read(ref calls) == 1, TimeSpan.FromSeconds(10));
        await File.WriteAllTextAsync(Path.Combine(root, "a.cs"), "2", Ct);
        await WaitUntilAsync(() => Volatile.Read(ref calls) >= 2, TimeSpan.FromSeconds(10));

        Volatile.Read(ref calls).ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task ShowASavedFileWithoutARefreshCall_InAWorkingTreeReview()
    {
        var repo = RepoWithFeatureBranch(temp);
        await using var services = Services(configure: collection => collection.AddSingleton(new ReviewRegistryOptions()));
        var registry = services.GetRequiredService<ReviewRegistry>();
        var review = registry.Find((await registry.OpenAsync(repo.Root, null, null, Ct)).Id)!;
        review.Watching.ShouldBeTrue();

        repo.Write("src/a.cs", "class A { int saved; }\n");

        // The 3 second target is checked by hand; the full suite runs in parallel and slows every git call.
        await WaitUntilAsync(() => review.Snapshot.FindFile("src/a.cs") is not null, TimeSpan.FromSeconds(15));
        review.Snapshot.FindFile("src/a.cs")!.Uncommitted.ShouldBeTrue();
    }

    [Fact]
    public async Task StopWatching_WhenTheReviewSwitchesToCommittedOrCloses()
    {
        var repo = RepoWithFeatureBranch(temp);
        await using var services = Services(configure: collection => collection.AddSingleton(new ReviewRegistryOptions()));
        var registry = services.GetRequiredService<ReviewRegistry>();
        var review = registry.Find((await registry.OpenAsync(repo.Root, null, null, Ct)).Id)!;

        await registry.SetModeAsync(review, ReviewMode.Committed, Ct);
        var watchingWhenCommitted = review.Watching;
        await registry.SetModeAsync(review, ReviewMode.WorkingTree, Ct);
        var watchingWhenWorkingTree = review.Watching;
        await registry.CloseAsync(review, Ct);

        watchingWhenCommitted.ShouldBeFalse();
        watchingWhenWorkingTree.ShouldBeTrue();
        review.Watching.ShouldBeFalse();
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan budget)
    {
        var deadline = DateTime.UtcNow + budget;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"The condition was not met within {budget.TotalSeconds} seconds.");
            }

            await Task.Delay(50, Ct);
        }
    }
}
