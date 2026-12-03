using System.Net;
using System.Net.Sockets;
using System.Text;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewBuilderShould : IDisposable
{
    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task CompareAgainstTheRemoteDefaultBranch_WhenTheRemoteReportsOne()
    {
        var origin = OriginWithDefaultBranch("develop");
        var repo = TestRepo.Clone(origin, temp.Combine("clone"));
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("a.cs", "changed\n").Commit();

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Base.ShouldBe("develop");
        snapshot.BaseRef.ShouldBe("origin/develop");
    }

    [Fact]
    public async Task AskTheRemoteForItsDefaultBranch_WhenOriginHeadIsNotSet()
    {
        var origin = OriginWithDefaultBranch("develop");
        var repo = TestRepo.Init(temp.Combine("repo"), "feature");
        repo.Git("remote", "add", "origin", origin);
        repo.Git("fetch", "--quiet", "origin");
        repo.Git("reset", "--quiet", "--hard", "origin/develop");
        repo.Write("a.cs", "changed\n").Commit();

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Base.ShouldBe("develop");
    }

    [Fact]
    public async Task CompareAgainstMain_WhenThereIsNoRemote()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("branch", "master", "main");

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Base.ShouldBe("main");
        snapshot.BaseRef.ShouldBe("main");
        snapshot.BaseStale.ShouldBeFalse();
    }

    [Fact]
    public async Task CompareAgainstMaster_WhenThereIsNoRemoteAndNoMain()
    {
        var repo = TestRepo.Init(temp.Combine("repo"), "master");
        repo.Write("a.cs", "a\n").Commit();
        repo.Git("checkout", "--quiet", "-b", "feature");

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Base.ShouldBe("master");
    }

    [Fact]
    public async Task CompareAgainstTheNamedBase_WhenTheDeveloperNamesOne()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Git("branch", "release/2.0", "main");

        var snapshot = await SnapshotAsync(repo, "feature", "release/2.0");

        snapshot.Base.ShouldBe("release/2.0");
        snapshot.BaseRef.ShouldBe("release/2.0");
    }

    [Fact]
    public async Task CompareAgainstTheRemoteCopy_WhenTheDeveloperNamesTheBaseWithItsRemote()
    {
        var origin = OriginWithDefaultBranch("develop");
        var repo = TestRepo.Clone(origin, temp.Combine("clone"));
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("a.cs", "changed\n").Commit();

        var snapshot = await SnapshotAsync(repo, "feature", "origin/develop");

        snapshot.Base.ShouldBe("develop");
        snapshot.BaseRef.ShouldBe("origin/develop");
        snapshot.BaseStale.ShouldBeFalse();
    }

    [Theory]
    [InlineData("main", "main")]
    [InlineData("origin/main", "main")]
    [InlineData("refs/remotes/origin/release/2.0", "release/2.0")]
    [InlineData("refs/heads/main", "main")]
    [InlineData("upstream/main", "upstream/main")]
    public void ReadTheBranchName_FromANamedBase(string requested, string expected) =>
        ReviewBuilder.BranchName(requested).ShouldBe(expected);

    [Theory]
    [InlineData("--upload-pack=touch x")]
    [InlineData("origin/-x")]
    [InlineData("refs/heads/")]
    [InlineData("+main:refs/heads/x")]
    [InlineData("main:refs/heads/x")]
    [InlineData("main..feature")]
    [InlineData("main x")]
    public void RefuseABaseThatGitWouldReadAsAnOption(string requested) =>
        Should.Throw<ExoCodeException>(() => ReviewBuilder.BranchName(requested));

    [Theory]
    [InlineData("C:/dev/worktrees/Shop/feature-x", "C:/dev/Shop/.git/worktrees/feature-x", "https://dev.azure.com/org/My%20Project/_git/Shop.Api", "Shop.Api")]
    [InlineData("C:/dev/worktrees/Shop/feature-x", "C:/dev/Shop/.git/worktrees/feature-x", null, "Shop")]
    [InlineData("C:/dev/Shop", "C:/dev/Shop/.git", null, "Shop")]
    [InlineData("C:/dev/Shop", "C:/dev/Shop/.git", "https://github.com/owner/shop", "shop")]
    public void NameTheRepo_FromItsRemoteElseItsMainFolder(string root, string gitDir, string? repoUrl, string expected) =>
        ReviewBuilder.RepoName(new RepoLocation(root, gitDir), repoUrl).ShouldBe(expected);

    [Fact]
    public async Task AskForABaseBranch_WhenNoDefaultBranchCanBeFound()
    {
        var repo = TestRepo.Init(temp.Combine("repo"), "trunk");
        repo.Write("a.cs", "a\n").Commit();
        repo.Git("checkout", "--quiet", "-b", "feature");

        var exception = await Should.ThrowAsync<ExoCodeException>(() => SnapshotAsync(repo, "feature"));

        exception.Message.ShouldContain("Name a base branch");
    }

    [Fact]
    public async Task FetchTheRemoteBase_BeforeComparing()
    {
        var origin = OriginWithDefaultBranch("main");
        var repo = TestRepo.Clone(origin, temp.Combine("clone"));
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("a.cs", "changed\n").Commit();
        var newBaseTip = PushToOrigin(origin, "main", "later.cs");

        var snapshot = await SnapshotAsync(repo, "feature");

        repo.Head("origin/main").ShouldBe(newBaseTip);
        snapshot.BaseStale.ShouldBeFalse();
    }

    [Fact]
    public async Task UseTheLastKnownBaseAndMarkItStale_WhenTheRemoteCannotBeReached()
    {
        var origin = OriginWithDefaultBranch("main");
        var repo = TestRepo.Clone(origin, temp.Combine("clone"));
        var knownBase = repo.Head("origin/main");
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("a.cs", "changed\n").Commit();
        repo.Git("remote", "set-url", "origin", temp.Combine("gone.git"));

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.BaseStale.ShouldBeTrue();
        snapshot.BaseRef.ShouldBe("origin/main");
        snapshot.MergeBase.ShouldBe(knownBase);
    }

    [Fact]
    public async Task CarryOnWithoutPrompting_WhenTheRemoteNeedsALogin()
    {
        var origin = OriginWithDefaultBranch("main");
        var repo = TestRepo.Clone(origin, temp.Combine("clone"));
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("a.cs", "changed\n").Commit();
        using var loginServer = new LoginRequiredServer();
        repo.Git("remote", "set-url", "origin", loginServer.Url);

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.BaseStale.ShouldBeTrue();
        snapshot.Files.Select(file => file.Path).ShouldBe(["a.cs"]);
    }

    [Fact]
    public async Task ListOnlyTheBranchChanges_WhenTheBaseMovedOnAfterTheBranchWasCut()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        repo.Git("checkout", "--quiet", "main");
        repo.Write("src/b.cs", "class B { int y; }\n").Commit();

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Files.Select(file => file.Path).ShouldBe(["src/a.cs"]);
    }

    [Fact]
    public async Task ReportEachKindOfChange()
    {
        var repo = TestRepo.Init(temp.Combine("repo"));
        repo.Write("edit.cs", "edit\n").Write("old.cs", "old\n").Write("x.cs", "a file long enough to be detected as renamed\n").Commit();
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Git("mv", "x.cs", "y.cs");
        repo.Write("new.cs", "new\n").Write("edit.cs", "edited\n").Delete("old.cs").Commit();

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Files.Select(file => (file.Path, file.OldPath, file.Status)).ShouldBe(
        [
            ("edit.cs", null, ChangeStatus.Modified),
            ("new.cs", null, ChangeStatus.Added),
            ("old.cs", null, ChangeStatus.Deleted),
            ("y.cs", "x.cs", ChangeStatus.Renamed),
        ]);
    }

    [Fact]
    public async Task SortFilesByPathIgnoringCase()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("b.cs", "b\n").Write("A.cs", "a\n").Write("src/C.cs", "c\n").Commit();

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Files.Select(file => file.Path).ShouldBe(["A.cs", "b.cs", "src/C.cs"]);
    }

    [Fact]
    public async Task OpenWithNoChangedFiles_WhenTheBranchHasNoCommitsBeyondTheBase()
    {
        var repo = RepoWithFeatureBranch(temp);

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.Files.ShouldBeEmpty();
        snapshot.MergeBase.ShouldBe(snapshot.Head);
    }

    [Fact]
    public async Task CountUncommittedFiles_WhenTheBranchIsCheckedOut()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        repo.Write("src/a.cs", "uncommitted\n");

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.UncommittedCount.ShouldBe(1);
    }

    [Fact]
    public async Task ReportNoUncommittedFiles_WhenTheBranchIsNotCheckedOut()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        repo.Git("checkout", "--quiet", "main");
        repo.Write("src/b.cs", "uncommitted\n");

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.UncommittedCount.ShouldBe(0);
        snapshot.Files.Select(file => file.Path).ShouldBe(["src/a.cs"]);
    }

    [Fact]
    public async Task MarkBinaryAndLargeFiles()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.WriteBytes("image.png", [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02])
            .Write("big.txt", new string('x', 1024 * 1024 + 1))
            .Write("src/a.cs", "class A { int x; }\n")
            .Commit();

        var snapshot = await SnapshotAsync(repo, "feature");

        snapshot.FindFile("image.png").ShouldNotBeNull().Binary.ShouldBeTrue();
        snapshot.FindFile("big.txt").ShouldNotBeNull().Large.ShouldBeTrue();
        snapshot.FindFile("src/a.cs").ShouldNotBeNull().ShouldSatisfyAllConditions(
            file => file.Binary.ShouldBeFalse(),
            file => file.Large.ShouldBeFalse());
    }

    private string OriginWithDefaultBranch(string branch)
    {
        var origin = TestRepo.InitBare(temp.Combine("origin.git"), branch);
        var seed = TestRepo.Init(temp.Combine("seed"), branch);
        seed.Write("README.md", "# Readme\n").Write("a.cs", "a\n").Commit("initial");
        seed.Git("push", "--quiet", origin, branch);
        return origin;
    }

    private string PushToOrigin(string origin, string branch, string file)
    {
        var seed = new TestRepo(temp.Combine("seed"));
        seed.Write(file, "later\n");
        var tip = seed.Commit("later");
        seed.Git("push", "--quiet", origin, branch);
        return tip;
    }

    /// <summary>An HTTP server that answers every request with a demand for a login.</summary>
    private sealed class LoginRequiredServer : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource stop = new();

        public LoginRequiredServer()
        {
            listener.Start();
            _ = Task.Run(AcceptAsync);
        }

        public string Url => $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/repo.git";

        public void Dispose()
        {
            stop.Cancel();
            listener.Stop();
            stop.Dispose();
        }

        private async Task AcceptAsync()
        {
            var response = Encoding.ASCII.GetBytes(
                "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"exocode\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    using var client = await listener.AcceptTcpClientAsync(stop.Token);
                    var stream = client.GetStream();
                    var buffer = new byte[8192];
                    _ = await stream.ReadAsync(buffer, stop.Token);
                    await stream.WriteAsync(response, stop.Token);
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
            {
            }
        }
    }
}
