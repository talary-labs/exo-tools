using Microsoft.Extensions.DependencyInjection;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class WorkingTreeReviewShould : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly ServiceProvider services = Services();
    private readonly TestRepo repo;

    public WorkingTreeReviewShould()
    {
        repo = RepoWithFeatureBranch(temp);
        repo.Write(".gitignore", "bin/\n").Write("src/old.cs", "class Old {}\n").Commit("ignore and old");
        repo.Git("checkout", "--quiet", "main");
        repo.Git("merge", "--quiet", "--ff-only", "feature");
        repo.Git("checkout", "--quiet", "feature");
        repo.Write("src/b.cs", "class B { int committed; }\n").Commit("feature commit");
    }

    private ReviewRegistry Registry => services.GetRequiredService<ReviewRegistry>();

    public void Dispose()
    {
        services.Dispose();
        temp.Dispose();
    }

    [Fact]
    public async Task OpenInWorkingTreeMode_WhenTheBranchIsCheckedOutAndNoModeIsGiven()
    {
        var review = await OpenAsync();

        review.Snapshot.Mode.ShouldBe(ReviewMode.WorkingTree);
        review.Snapshot.ModeReason.ShouldBeNull();
        review.Snapshot.WorkingTreeVersion.ShouldNotBeNull();
    }

    [Fact]
    public async Task OpenInCommittedModeWithTheReason_WhenTheWorkingTreeIsAskedForABranchNotCheckedOut()
    {
        repo.Git("checkout", "--quiet", "main");

        var review = await OpenAsync("feature", ReviewMode.WorkingTree);

        review.Snapshot.Mode.ShouldBe(ReviewMode.Committed);
        review.Snapshot.ModeReason.ShouldBe("branch-not-checked-out");
        review.Snapshot.WorkingTreeVersion.ShouldBeNull();
    }

    [Fact]
    public async Task OpenInCommittedModeWithTheReason_WhenTheBranchIsNotCheckedOutAndNoModeIsGiven()
    {
        repo.Git("checkout", "--quiet", "main");

        var review = await OpenAsync("feature");

        review.Snapshot.Mode.ShouldBe(ReviewMode.Committed);
        review.Snapshot.ModeReason.ShouldBe("branch-not-checked-out");
    }

    [Fact]
    public async Task LeaveUncommittedEditsOut_WhenCommittedModeIsChosen()
    {
        repo.Write("src/a.cs", "class A { int edited; }\n").Write("src/new.cs", "class New {}\n");

        var review = await OpenAsync(mode: ReviewMode.Committed);

        review.Snapshot.Mode.ShouldBe(ReviewMode.Committed);
        review.Snapshot.ModeReason.ShouldBeNull();
        Paths(review).ShouldBe(["src/b.cs"]);
        review.Snapshot.UncommittedCount.ShouldBe(2);
    }

    [Fact]
    public async Task ReportNoUncommittedFilesLeftOut_InWorkingTreeMode()
    {
        repo.Write("src/a.cs", "class A { int edited; }\n").Write("src/new.cs", "class New {}\n");

        var review = await OpenAsync();

        review.Snapshot.UncommittedCount.ShouldBe(0);
    }

    [Fact]
    public async Task ListAnUncommittedEdit_WithItsSavedContent()
    {
        repo.Write("src/a.cs", "class A { int edited; }\n");

        var review = await OpenAsync();

        var file = review.Snapshot.FindFile("src/a.cs").ShouldNotBeNull();
        file.Status.ShouldBe(ChangeStatus.Modified);
        file.Uncommitted.ShouldBeTrue();
        (await ContentAsync(review, "src/a.cs")).ShouldBe("class A { int edited; }\n");
        review.Snapshot.FindFile("src/b.cs").ShouldNotBeNull().Uncommitted.ShouldBeFalse();
    }

    [Fact]
    public async Task ShowTheSavedContent_OfAStagedRenameEditedAgain()
    {
        var lines = string.Concat(Enumerable.Range(1, 20).Select(line => $"// line {line}\n"));
        repo.Git("checkout", "--quiet", "main");
        repo.Write("src/long.cs", lines).Commit("long file");
        repo.Git("checkout", "--quiet", "feature");
        repo.Git("merge", "--quiet", "main");
        repo.Git("mv", "src/long.cs", "src/renamed.cs");
        repo.Write("src/renamed.cs", lines + "// edited\n");

        var review = await OpenAsync();

        review.Snapshot.FindFile("src/renamed.cs").ShouldNotBeNull().Status.ShouldBe(ChangeStatus.Renamed);
        (await ContentAsync(review, "src/renamed.cs")).ShouldBe(lines + "// edited\n");
    }

    [Fact]
    public async Task ListAStagedEdit()
    {
        repo.Write("src/a.cs", "class A { int staged; }\n").Git("add", "src/a.cs");

        var review = await OpenAsync();

        review.Snapshot.FindFile("src/a.cs").ShouldNotBeNull().Uncommitted.ShouldBeTrue();
        (await ContentAsync(review, "src/a.cs")).ShouldBe("class A { int staged; }\n");
    }

    [Fact]
    public async Task ListANewUntrackedFileAsAdded()
    {
        repo.Write("src/new.cs", "class New {}\n");

        var review = await OpenAsync();

        var file = review.Snapshot.FindFile("src/new.cs").ShouldNotBeNull();
        file.Status.ShouldBe(ChangeStatus.Added);
        file.BaseBlob.ShouldBeNull();
        file.Uncommitted.ShouldBeTrue();
        (await ContentAsync(review, "src/new.cs")).ShouldBe("class New {}\n");
    }

    [Fact]
    public async Task NeverListAnIgnoredFile()
    {
        repo.Write("bin/app.dll", "binary output");

        var review = await OpenAsync();

        Paths(review).ShouldNotContain("bin/app.dll");
    }

    [Fact]
    public async Task ListAFileDeletedFromDiskAsDeleted()
    {
        repo.Delete("src/old.cs");

        var review = await OpenAsync();

        var file = review.Snapshot.FindFile("src/old.cs").ShouldNotBeNull();
        file.Status.ShouldBe(ChangeStatus.Deleted);
        file.HeadBlob.ShouldBeNull();
        file.Uncommitted.ShouldBeTrue();
    }

    [Fact]
    public async Task DropAFile_WhenItsEditIsUndone()
    {
        var original = await File.ReadAllTextAsync(Path.Combine(repo.Root, "src/a.cs"), Ct);
        repo.Write("src/a.cs", "class A { int edited; }\n");
        var review = await OpenAsync();
        Paths(review).ShouldContain("src/a.cs");

        repo.Write("src/a.cs", original);
        (await Registry.RefreshNowAsync(review, Ct)).ShouldBeTrue();

        Paths(review).ShouldNotContain("src/a.cs");
    }

    [Fact]
    public async Task ShowAnUnchangedFileInTheTree_AndAnUntrackedOne()
    {
        repo.Write("src/new.cs", "class New {}\n");
        repo.Delete("src/old.cs");
        var review = await OpenAsync();

        var tree = await review.TreeAsync(services.GetRequiredService<GitReader>(), Ct);

        tree.Select(file => file.Path).ShouldContain("README.md");
        tree.Select(file => file.Path).ShouldContain("src/new.cs");
        tree.Select(file => file.Path).ShouldNotContain("src/old.cs");
    }

    [Fact]
    public async Task ChangeTheVersionAndAnnounceIt_OnlyWhenTheWorkingTreeChanges()
    {
        var review = await OpenAsync();
        var version = review.Snapshot.WorkingTreeVersion;
        using var subscription = services.GetRequiredService<ReviewEvents>().Subscribe(review.Id);

        var unchanged = await Registry.RefreshNowAsync(review, Ct);
        var announcedWhenUnchanged = Drain(subscription).OfType<ReviewUpdated>().Count();
        repo.Write("src/a.cs", "class A { int edited; }\n");
        var changed = await Registry.RefreshNowAsync(review, Ct);
        var announcedWhenChanged = Drain(subscription).OfType<ReviewUpdated>().Count();

        unchanged.ShouldBeFalse();
        announcedWhenUnchanged.ShouldBe(0);
        changed.ShouldBeTrue();
        announcedWhenChanged.ShouldBe(1);
        review.Snapshot.WorkingTreeVersion.ShouldNotBe(version);
    }

    [Fact]
    public async Task AnnounceANewCommit_WhenTheWorkingTreeContentStaysTheSame()
    {
        repo.Write("src/a.cs", "class A { int edited; }\n");
        var review = await OpenAsync();
        var version = review.Snapshot.WorkingTreeVersion;
        using var subscription = services.GetRequiredService<ReviewEvents>().Subscribe(review.Id);

        repo.Commit("commit the edit");
        (await Registry.RefreshAsync(review, Ct)).ShouldBeTrue();

        review.Snapshot.WorkingTreeVersion.ShouldBe(version);
        review.Snapshot.FindFile("src/a.cs").ShouldNotBeNull().Uncommitted.ShouldBeFalse();
        Drain(subscription).OfType<ReviewUpdated>().ShouldHaveSingleItem().Head.ShouldBe(repo.Head());
    }

    [Fact]
    public async Task SwitchToCommittedCodeAndBack()
    {
        repo.Write("src/a.cs", "class A { int edited; }\n");
        var review = await OpenAsync();

        await Registry.SetModeAsync(review, ReviewMode.Committed, Ct);
        var committed = Paths(review);
        await Registry.SetModeAsync(review, ReviewMode.WorkingTree, Ct);

        committed.ShouldBe(["src/b.cs"]);
        review.Snapshot.Mode.ShouldBe(ReviewMode.WorkingTree);
        Paths(review).ShouldContain("src/a.cs");
    }

    [Fact]
    public async Task RefuseTheWorkingTree_WhenTheBranchIsNotCheckedOut()
    {
        var review = await OpenAsync();
        repo.Git("checkout", "--quiet", "main");

        var refused = await Should.ThrowAsync<ReviewRequestException>(() => Registry.SetModeAsync(review, ReviewMode.WorkingTree, Ct));

        refused.Code.ShouldBe("branch-not-checked-out");
    }

    [Fact]
    public async Task KeepTheChosenMode_WhenTheReviewIsOpenedAgainWithoutOne()
    {
        var review = await OpenAsync(mode: ReviewMode.Committed);

        await OpenAsync();

        review.Snapshot.Mode.ShouldBe(ReviewMode.Committed);
    }

    [Fact]
    public async Task RebuildAWorkingTreeReview_OnTheSafetyInterval()
    {
        await using var safety = Services(configure: collection =>
            collection.AddSingleton(new ReviewRegistryOptions(WatchWorkingTree: false, SafetyRebuildInterval: TimeSpan.Zero)));
        var registry = safety.GetRequiredService<ReviewRegistry>();
        var review = registry.Find((await registry.OpenAsync(repo.Root, null, null, Ct)).Id)!;

        repo.Write("src/a.cs", "class A { int edited; }\n");
        await registry.RefreshAsync(Ct);

        Paths(review).ShouldContain("src/a.cs");
    }

    [Fact]
    public async Task OnlyCheckTheHead_WhenPollingBeforeTheSafetyInterval()
    {
        var review = await OpenAsync();

        repo.Write("src/a.cs", "class A { int edited; }\n");
        await Registry.RefreshAsync(Ct);

        Paths(review).ShouldNotContain("src/a.cs");
    }

    private async Task<OpenReview> OpenAsync(string? branch = null, ReviewMode? mode = null) =>
        Registry.Find((await Registry.OpenAsync(repo.Root, branch, null, mode, takeOver: false, Ct)).Id)!;

    private async Task<string?> ContentAsync(OpenReview review, string path) =>
        (await services.GetRequiredService<ReviewContentReader>().ReadAsync(review, path, ReviewSide.Head, false, Ct))!.Content;

    private static List<string> Paths(OpenReview review) => [.. review.Snapshot.Files.Select(file => file.Path)];

    private static List<ReviewEvent> Drain(ReviewEvents.Subscription subscription)
    {
        List<ReviewEvent> received = [];
        while (subscription.Reader.TryRead(out var update))
        {
            received.Add(update);
        }

        return received;
    }
}
