using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using NSubstitute;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewRegistryShould : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly ServiceProvider services = Services();

    private ReviewRegistry Registry => services.GetRequiredService<ReviewRegistry>();

    public void Dispose()
    {
        services.Dispose();
        temp.Dispose();
    }

    [Fact]
    public async Task OpenTheCheckedOutBranch_AndStartTheServer()
    {
        var repo = RepoWithFeatureBranch(temp);

        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);

        var review = Registry.Find(opened.Id).ShouldNotBeNull();
        review.Snapshot.Branch.ShouldBe("feature");
        opened.Id.ShouldBe(ReviewId.For(review.Snapshot.RepoRoot, "feature"));
        opened.Url.AbsolutePath.ShouldBe($"/reviews/{opened.Id}");
        await services.GetRequiredService<IReviewServer>().Received(1).EnsureStartedAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OpenANamedBranchFromASubfolder()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("checkout", "--quiet", "-b", "other");

        var opened = await Registry.OpenAsync(Path.Combine(repo.Root, "src"), "feature", "main", Ct);

        var snapshot = Registry.Find(opened.Id).ShouldNotBeNull().Snapshot;
        snapshot.Branch.ShouldBe("feature");
        snapshot.RepoRoot.ShouldNotContain('\\');
        snapshot.RepoName.ShouldBe("repo");
    }

    [Fact]
    public async Task Refuse_WhenTheFolderIsNotAGitRepo()
    {
        var exception = await Should.ThrowAsync<ExoCodeException>(() => Registry.OpenAsync(temp.Path, null, null, Ct));

        exception.Message.ShouldContain("is not a git repo");
    }

    [Fact]
    public async Task Refuse_WhenTheBranchDoesNotExist()
    {
        var repo = RepoWithFeatureBranch(temp);

        var exception = await Should.ThrowAsync<ExoCodeException>(
            () => Registry.OpenAsync(repo.Root, "does-not-exist", null, Ct));

        exception.Message.ShouldContain("Branch 'does-not-exist' does not exist");
    }

    [Fact]
    public async Task Refuse_WhenHeadIsDetachedAndNoBranchIsNamed()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("checkout", "--quiet", "--detach");

        var exception = await Should.ThrowAsync<ExoCodeException>(() => Registry.OpenAsync(repo.Root, null, null, Ct));

        exception.Message.ShouldContain("detached");
    }

    [Fact]
    public async Task KeepTicks_WhenTheReviewIsOpenedAgain()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        (await Registry.Find(opened.Id).ShouldNotBeNull().SetViewedAsync("src/a.cs", true, Ct)).ShouldBeTrue();

        using var restarted = Services();
        var reopened = await restarted.GetRequiredService<ReviewRegistry>().OpenAsync(repo.Root, null, null, Ct);

        var review = restarted.GetRequiredService<ReviewRegistry>().Find(reopened.Id).ShouldNotBeNull();
        reopened.Id.ShouldBe(opened.Id);
        review.IsViewedUnlocked(review.Snapshot.FindFile("src/a.cs")!).ShouldBeTrue();
    }

    [Fact]
    public async Task KeepReviewStateOutOfTheChangesToCommit()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);

        await Registry.Find(opened.Id).ShouldNotBeNull().SetViewedAsync("src/a.cs", true, Ct);

        repo.Git("status", "--porcelain").ShouldBeEmpty();
        File.Exists(Path.Combine(repo.Root, ".git", "exocode", "feature.json")).ShouldBeTrue();
    }

    [Fact]
    public async Task ClearOnlyTheTickOfAFileThatChanged_WhenANewCommitLands()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Write("src/b.cs", "class B { int y; }\n").Commit();
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        var review = Registry.Find(opened.Id).ShouldNotBeNull();
        await review.SetViewedAsync("src/a.cs", true, Ct);
        await review.SetViewedAsync("src/b.cs", true, Ct);

        repo.Write("src/a.cs", "class A { int z; }\n").Commit();
        await Registry.RefreshAsync(Ct);

        review.IsViewedUnlocked(review.Snapshot.FindFile("src/a.cs")!).ShouldBeFalse();
        review.IsViewedUnlocked(review.Snapshot.FindFile("src/b.cs")!).ShouldBeTrue();
    }

    [Fact]
    public async Task KeepATickOnADeletedFile_UntilItIsRestored()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Delete("src/b.cs").Commit();
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        var review = Registry.Find(opened.Id).ShouldNotBeNull();
        await review.SetViewedAsync("src/b.cs", true, Ct);

        repo.Write("other.cs", "other\n").Commit();
        await Registry.RefreshAsync(Ct);

        review.IsViewedUnlocked(review.Snapshot.FindFile("src/b.cs")!).ShouldBeTrue();
    }

    [Fact]
    public async Task UntickAFile_WhenAskedTo()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        var review = Registry.Find(opened.Id).ShouldNotBeNull();
        await review.SetViewedAsync("src/a.cs", true, Ct);

        await review.SetViewedAsync("src/a.cs", false, Ct);

        review.IsViewedUnlocked(review.Snapshot.FindFile("src/a.cs")!).ShouldBeFalse();
    }

    [Fact]
    public async Task RefuseToTickAFileThatIsNotChanged()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);

        (await Registry.Find(opened.Id).ShouldNotBeNull().SetViewedAsync("README.md", true, Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task RebuildAndAnnounceTheNewHead_WhenANewCommitLands()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        using var subscription = services.GetRequiredService<ReviewEvents>().Subscribe(opened.Id);

        var newHead = repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        await Registry.RefreshAsync(Ct);

        subscription.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBe(new ReviewUpdated(opened.Id, newHead));
        Registry.Find(opened.Id).ShouldNotBeNull().Snapshot.Files.Select(file => file.Path).ShouldBe(["src/a.cs"]);
    }

    [Fact]
    public async Task StayQuiet_WhenTheHeadHasNotMoved()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        using var subscription = services.GetRequiredService<ReviewEvents>().Subscribe(opened.Id);

        await Registry.RefreshAsync(Ct);

        subscription.Reader.TryRead(out _).ShouldBeFalse();
    }

    [Fact]
    public async Task PickUpANewCommitWithinTwoPollIntervals_WhenPolling()
    {
        var repo = RepoWithFeatureBranch(temp);
        var opened = await Registry.OpenAsync(repo.Root, null, null, Ct);
        using var subscription = services.GetRequiredService<ReviewEvents>().Subscribe(opened.Id);
        using var poller = new ReviewPoller(Registry);
        await poller.StartAsync(Ct);

        var newHead = repo.Write("src/a.cs", "class A { int x; }\n").Commit();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(ReviewPoller.Interval * 2.5);
        var update = await subscription.Reader.ReadAsync(timeout.Token);
        await poller.StopAsync(Ct);
        update.ShouldBeOfType<ReviewUpdated>().Head.ShouldBe(newHead);
    }
}
