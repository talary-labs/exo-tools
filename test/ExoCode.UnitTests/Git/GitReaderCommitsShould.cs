using ExoCode.Git;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Git;

public sealed class GitReaderCommitsShould : IDisposable
{
    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task ListTheBranchsCommits_NewestFirst_WithTheirFileCounts()
    {
        var repo = RepoWithFeatureBranch(temp);
        var mergeBase = repo.Head();
        var first = repo.Write("src/a.cs", "class A { }\n").Commit("Change A");
        var second = repo.Write("src/b.cs", "class B { }\n").Write("src/c.cs", "class C {}\n").Commit("Change B and add C");

        var commits = await RepoReader.CommitsAsync(repo.Root, mergeBase, second, 200, Ct);

        commits.Select(c => c.Sha).ShouldBe([second, first]);
        commits[0].Subject.ShouldBe("Change B and add C");
        commits[0].Author.ShouldBe("ExoCode Tests");
        commits[0].FileCount.ShouldBe(2);
        commits[1].FileCount.ShouldBe(1);
    }

    [Fact]
    public async Task GiveTheFilesOfOneCommit_AgainstItsParent()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { }\n").Commit("Change A");
        var second = repo.Write("src/b.cs", "class B { }\n").Commit("Change B");

        var files = await RepoReader.CommitChangesAsync(repo.Root, second, Ct);

        var file = files.ShouldHaveSingleItem();
        file.Path.ShouldBe("src/b.cs");
        file.Status.ShouldBe(ChangeStatus.Modified);
    }

    [Fact]
    public async Task GiveEveryFileOfARootCommit_AsAdded()
    {
        var repo = TestRepo.Init(temp.Combine("repo"));
        var root = repo.Write("a.txt", "a\n").Write("b.txt", "b\n").Commit("initial");

        var files = await RepoReader.CommitChangesAsync(repo.Root, root, Ct);

        files.Select(f => f.Status).ShouldBe([ChangeStatus.Added, ChangeStatus.Added]);
    }
}
