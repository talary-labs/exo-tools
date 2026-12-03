using Microsoft.Extensions.DependencyInjection;
using ExoCode.AzureDevOps;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.FakeAzureDevOpsReader;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class PullRequestThreadPlacerShould : IAsyncLifetime
{
    private const string MissingCommit = "1234567890abcdef1234567890abcdef12345678";

    private CommentFixture fixture = null!;

    private TestRepo Repo => fixture.Repo;

    private PullRequestThreadPlacer Placer => fixture.Services.GetRequiredService<PullRequestThreadPlacer>();

    public async ValueTask InitializeAsync() => fixture = await CommentFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task PlaceTheThreadOnTheReportedLines_WhenTheBranchTipIsTheIterationCommit()
    {
        // Arrange
        var snapshot = fixture.Review.Snapshot;

        // Act
        var placed = await PlaceAsync(snapshot, Thread(1, "src/a.cs", 40, snapshot.Head));

        // Assert
        placed.Outdated.ShouldBeFalse();
        placed.Overview.ShouldBeFalse();
        placed.File.ShouldBe("src/a.cs");
        placed.Side.ShouldBe(ReviewSide.Head);
        placed.Position.ShouldNotBeNull().StartLine.ShouldBe(40);
        placed.Position.Commit.ShouldBe(snapshot.Head);
        placed.Anchor.ShouldBe(new AnchorView(snapshot.Head, "src/a.cs", 40, 40, "line 40"));
    }

    [Fact]
    public async Task MoveTheThread_WhenALocalCommitAddsLinesAbove()
    {
        // Arrange
        var iterationCommit = fixture.Review.Snapshot.Head;
        Repo.Write("src/a.cs", CommentFixture.Lines(60, Changed(10, "line 10\nnew a\nnew b"))).Commit("local");
        var snapshot = await SnapshotAsync(Repo, "feature");

        // Act
        var placed = await PlaceAsync(snapshot, Thread(1, "src/a.cs", 40, iterationCommit, endLine: 41));

        // Assert
        placed.Outdated.ShouldBeFalse();
        (placed.Position!.StartLine, placed.Position.EndLine).ShouldBe((42, 43));
        placed.Position.Commit.ShouldBe(snapshot.Head);
        placed.Anchor!.Code.ShouldBe("line 40\nline 41");
    }

    [Fact]
    public async Task OutdateTheThread_WhenALocalCommitChangesItsLines()
    {
        // Arrange
        var iterationCommit = fixture.Review.Snapshot.Head;
        Repo.Write("src/a.cs", CommentFixture.Lines(60, Changed(40, "line 40 changed"))).Commit("local");
        var snapshot = await SnapshotAsync(Repo, "feature");

        // Act
        var placed = await PlaceAsync(snapshot, Thread(1, "src/a.cs", 40, iterationCommit));

        // Assert
        placed.Outdated.ShouldBeTrue();
        placed.Overview.ShouldBeTrue();
        placed.Position.ShouldBeNull();
        placed.File.ShouldBe("src/a.cs");
        placed.Anchor.ShouldBe(new AnchorView(iterationCommit, "src/a.cs", 40, 40, "line 40"));
    }

    [Fact]
    public async Task OutdateTheThreadWithoutCode_WhenItsCommitIsMissingLocally()
    {
        // Act
        var placed = await PlaceAsync(fixture.Review.Snapshot, Thread(1, "src/a.cs", 40, MissingCommit), fetchMissing: true);

        // Assert
        placed.Outdated.ShouldBeTrue();
        placed.Overview.ShouldBeTrue();
        placed.Anchor.ShouldBe(new AnchorView(MissingCommit, "src/a.cs", 40, 40, null));
    }

    [Fact]
    public async Task OutdateTheThread_WhenItsLinesAreBeyondTheFile()
    {
        // Act
        var placed = await PlaceAsync(fixture.Review.Snapshot, Thread(1, "src/a.cs", 70, fixture.Review.Snapshot.Head));

        // Assert
        placed.Outdated.ShouldBeTrue();
        placed.Anchor!.Code.ShouldBeNull();
    }

    [Fact]
    public async Task PlaceABaseSideThreadOnTheLocalMergeBase()
    {
        // Arrange
        var snapshot = fixture.Review.Snapshot;

        // Act
        var placed = await PlaceAsync(snapshot, Thread(1, "src/a.cs", 20, snapshot.MergeBase, AzureDevOpsSide.Base));

        // Assert
        placed.Outdated.ShouldBeFalse();
        placed.Side.ShouldBe(ReviewSide.Base);
        placed.Position!.Commit.ShouldBe(snapshot.MergeBase);
        placed.Position.StartLine.ShouldBe(20);
    }

    [Fact]
    public async Task ListThreadsWithoutLinesInTheOverview()
    {
        // Arrange
        var snapshot = fixture.Review.Snapshot;

        // Act
        var placed = await Placer.PlaceAsync(
            snapshot, [Thread(1, null, null, null), Thread(2, "src/a.cs", null, snapshot.Head)], fetchMissing: false, Ct);

        // Assert
        placed.ShouldAllBe(thread => thread.Overview && !thread.Outdated && thread.Side == null && thread.Anchor == null);
        placed.Select(thread => thread.File).ShouldBe([null, "src/a.cs"]);
    }

    [Fact]
    public async Task FetchTheIterationCommit_WhenItIsOnlyOnTheRemote()
    {
        // Arrange
        using var temp = new TempFolder();
        var origin = TestRepo.InitBare(temp.Combine("origin.git"));
        TestRepo.RunGit(origin, "config", "uploadpack.allowReachableSHA1InWant", "true");
        var local = TestRepo.Clone(origin, temp.Combine("local"));
        local.Git("symbolic-ref", "HEAD", "refs/heads/main");
        local.Write("src/a.cs", CommentFixture.Lines(60)).Commit("initial");
        local.Git("push", "--quiet", "origin", "main");
        local.Git("checkout", "--quiet", "-b", "feature");
        local.Write("src/a.cs", CommentFixture.Lines(60, Changed(1, "changed 1"))).Commit("feature");
        local.Git("push", "--quiet", "origin", "feature");

        var colleague = TestRepo.Clone(origin, temp.Combine("colleague"));
        colleague.Git("checkout", "--quiet", "feature");
        colleague.Write("src/a.cs", CommentFixture.Lines(60, Changed(1, "changed 1\npushed"))).Commit("pushed");
        colleague.Git("push", "--quiet", "origin", "feature");
        var iterationCommit = colleague.Head();
        var snapshot = await SnapshotAsync(local, "feature");

        // Act
        var placed = await PlaceAsync(snapshot, Thread(1, "src/a.cs", 41, iterationCommit), fetchMissing: true);

        // Assert
        placed.Outdated.ShouldBeFalse();
        placed.Position!.StartLine.ShouldBe(40);
        placed.Anchor!.Code.ShouldBe("line 40");
        local.Git("rev-parse", "refs/remotes/origin/feature").ShouldNotBe(iterationCommit);
    }

    private async Task<PlacedAdoThread> PlaceAsync(ReviewSnapshot snapshot, AzureDevOpsThread thread, bool fetchMissing = false) =>
        (await Placer.PlaceAsync(snapshot, [thread], fetchMissing, Ct)).Single();

    private static Func<int, string> Changed(int line, string text) => number => number == line ? text : number == 1 ? "changed 1" : $"line {number}";
}
