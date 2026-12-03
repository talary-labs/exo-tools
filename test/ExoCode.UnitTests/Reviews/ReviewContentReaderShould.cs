using Microsoft.Extensions.Logging.Abstractions;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewContentReaderShould : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly ReviewContentReader reader = new(RepoReader);

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task ReadTheMergeBaseAndTheBranchTip_ForAModifiedFile()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        var review = await OpenAsync(repo);

        var baseSide = await reader.ReadAsync(review, "src/a.cs", ReviewSide.Base, false, Ct);
        var headSide = await reader.ReadAsync(review, "src/a.cs", ReviewSide.Head, false, Ct);

        baseSide.ShouldNotBeNull().Content.ShouldBe("class A {}\n");
        headSide.ShouldNotBeNull().Content.ShouldBe("class A { int x; }\n");
    }

    [Fact]
    public async Task ReadTheOldPathOnTheBaseSide_ForARenamedFile()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("mv", "src/a.cs", "src/renamed.cs");
        repo.Commit();
        var review = await OpenAsync(repo);

        var baseSide = await reader.ReadAsync(review, "src/renamed.cs", ReviewSide.Base, false, Ct);

        baseSide.ShouldNotBeNull().Content.ShouldBe("class A {}\n");
    }

    [Fact]
    public async Task ShowAnEmptyBaseSide_ForAnAddedFile()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("new.cs", "new\n").Commit();
        var review = await OpenAsync(repo);

        var baseSide = await reader.ReadAsync(review, "new.cs", ReviewSide.Base, false, Ct);

        baseSide.ShouldNotBeNull().ShouldSatisfyAllConditions(
            content => content.Content.ShouldBeNull(),
            content => content.Size.ShouldBe(0));
    }

    [Fact]
    public async Task ShowAnEmptyHeadSide_ForADeletedFile()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Delete("src/b.cs").Commit();
        var review = await OpenAsync(repo);

        var headSide = await reader.ReadAsync(review, "src/b.cs", ReviewSide.Head, false, Ct);
        var baseSide = await reader.ReadAsync(review, "src/b.cs", ReviewSide.Base, false, Ct);

        headSide.ShouldNotBeNull().Content.ShouldBeNull();
        baseSide.ShouldNotBeNull().Content.ShouldBe("class B {}\n");
    }

    [Fact]
    public async Task ShowNoContent_ForABinaryFile()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.WriteBytes("image.png", [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01]).Commit();
        var review = await OpenAsync(repo);

        var headSide = await reader.ReadAsync(review, "image.png", ReviewSide.Head, true, Ct);

        headSide.ShouldNotBeNull().ShouldSatisfyAllConditions(
            content => content.Binary.ShouldBeTrue(),
            content => content.Content.ShouldBeNull(),
            content => content.Size.ShouldBe(6));
    }

    [Fact]
    public async Task HoldBackAFileOverOneMegabyte_UntilForced()
    {
        var repo = RepoWithFeatureBranch(temp);
        var big = new string('x', 1024 * 1024 + 1);
        repo.Write("big.txt", big).Commit();
        var review = await OpenAsync(repo);

        var held = await reader.ReadAsync(review, "big.txt", ReviewSide.Head, false, Ct);
        var forced = await reader.ReadAsync(review, "big.txt", ReviewSide.Head, true, Ct);

        held.ShouldNotBeNull().ShouldSatisfyAllConditions(
            content => content.Large.ShouldBeTrue(),
            content => content.Content.ShouldBeNull(),
            content => content.Size.ShouldBe(big.Length));
        forced.ShouldNotBeNull().ShouldSatisfyAllConditions(
            content => content.Large.ShouldBeTrue(),
            content => content.Content.ShouldBe(big));
    }

    [Fact]
    public async Task HoldBackAFileOverFiveThousandLines_UntilForced()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("long.txt", string.Concat(Enumerable.Repeat("line\n", 5001))).Commit();
        var review = await OpenAsync(repo);

        var held = await reader.ReadAsync(review, "long.txt", ReviewSide.Head, false, Ct);
        var forced = await reader.ReadAsync(review, "long.txt", ReviewSide.Head, true, Ct);

        held.ShouldNotBeNull().ShouldSatisfyAllConditions(
            content => content.Large.ShouldBeTrue(),
            content => content.Content.ShouldBeNull());
        forced.ShouldNotBeNull().Content.ShouldNotBeNull().Length.ShouldBe(5001 * 5);
    }

    [Fact]
    public async Task ShowCommittedContent_WhenTheFileHasUncommittedEdits()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "committed\n").Commit();
        repo.Write("src/a.cs", "uncommitted\n");
        var review = await OpenAsync(repo);

        var headSide = await reader.ReadAsync(review, "src/a.cs", ReviewSide.Head, false, Ct);

        headSide.ShouldNotBeNull().Content.ShouldBe("committed\n");
        review.Snapshot.UncommittedCount.ShouldBe(1);
    }

    [Fact]
    public async Task ListAndReadUnchangedFiles_ForWholeRepoBrowsing()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        var review = await OpenAsync(repo);

        var tree = await review.TreeAsync(RepoReader, Ct);
        var readme = await reader.ReadAsync(review, "README.md", ReviewSide.Head, false, Ct);

        tree.Select(file => file.Path).ShouldBe(["README.md", "src/a.cs", "src/b.cs"]);
        readme.ShouldNotBeNull().Content.ShouldBe("# Readme\n");
    }

    [Fact]
    public async Task ReturnNothing_ForAPathOutsideTheBranch()
    {
        var repo = RepoWithFeatureBranch(temp);
        var review = await OpenAsync(repo);

        var content = await reader.ReadAsync(review, "missing.cs", ReviewSide.Head, false, Ct);

        content.ShouldBeNull();
    }

    private static async Task<OpenReview> OpenAsync(TestRepo repo)
    {
        var location = await RepoReader.LocateAsync(repo.Root, Ct);
        var target = new ReviewTarget(location, "feature", null);
        var snapshot = await new ReviewBuilder(RepoReader).OpenAsync(target, ReviewMode.Committed, Ct);
        return new OpenReview("id", target, snapshot, new ReviewStateStore(location.GitDir, "feature", NullLogger.Instance));
    }
}
