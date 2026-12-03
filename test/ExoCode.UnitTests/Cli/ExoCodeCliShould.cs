using System.CommandLine;
using ExoCode.Cli;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Cli;

public sealed class ExoCodeCliShould : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    public void Dispose()
    {
        temp.Dispose();
        output.Dispose();
        error.Dispose();
    }

    [Fact]
    public async Task PrintHelp_WhenAskedForHelp()
    {
        var exitCode = await RunAsync("--help");

        exitCode.ShouldBe(0);
        output.ToString().ShouldContain("open");
    }

    [Fact]
    public async Task PrintThePackageVersion_WhenAskedForTheVersion()
    {
        var exitCode = await RunAsync("--version");

        exitCode.ShouldBe(0);
        output.ToString().Trim().ShouldBe(Exo.Platform.Hosting.ToolUpdates.CurrentOf(typeof(ExoCodeCli).Assembly));
    }

    [Fact]
    public async Task ListTheSkillAndDoctorCommands_InHelp()
    {
        await RunAsync("--help");

        output.ToString().ShouldContain("skill");
        output.ToString().ShouldContain("doctor");
    }

    [Fact]
    public async Task StopWithAMessage_WhenTheFolderIsNotAGitRepo()
    {
        var exitCode = await RunAsync("open", "--repo", temp.Path, "--no-browser");

        exitCode.ShouldBe(1);
        error.ToString().ShouldContain("is not a git repo");
        output.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task StopWithAMessage_WhenTheBranchDoesNotExist()
    {
        var repo = RepoWithFeatureBranch(temp);

        var exitCode = await RunAsync("open", "--repo", repo.Root, "--branch", "does-not-exist", "--no-browser");

        exitCode.ShouldBe(1);
        error.ToString().ShouldContain("Branch 'does-not-exist' does not exist");
    }

    [Fact]
    public async Task SuggestTakingOver_WhenAnotherSessionHasTheBranchOpen()
    {
        var repo = RepoWithFeatureBranch(temp);
        using var other = new OtherProcess();
        other.Holds(Path.Combine(repo.Root, ".git", "exocode", "feature.server.json"), "review");

        var exitCode = await RunAsync("open", "--repo", repo.Root, "--no-browser");

        exitCode.ShouldBe(1);
        error.ToString().ShouldContain("open in another ExoCode session");
        error.ToString().ShouldContain("--take-over");
    }

    [Fact]
    public async Task PrintTheReviewAddressAndServeUntilStopped()
    {
        var repo = RepoWithFeatureBranch(temp);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        var run = RunAsync(stop.Token, "open", "--repo", repo.Root, "--no-browser");
        var address = await WaitForAddressAsync();
        using var http = new HttpClient();
        var response = await http.GetAsync(address, Ct);
        await stop.CancelAsync();
        var exitCode = await run;

        address.ShouldStartWith("http://127.0.0.1:");
        address.ShouldContain("/reviews/");
        address.ShouldContain("?token=");
        response.IsSuccessStatusCode.ShouldBeTrue();
        exitCode.ShouldBe(0);
    }

    [Fact]
    public async Task ServeTheReview_WhenTakingItOver()
    {
        var repo = RepoWithFeatureBranch(temp);
        using var other = new OtherProcess();
        var sessionPath = Path.Combine(repo.Root, ".git", "exocode", "feature.server.json");
        other.Holds(sessionPath, "review");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        var run = RunAsync(stop.Token, "open", "--repo", repo.Root, "--no-browser", "--take-over");
        var address = await WaitForAddressAsync();
        var holder = ExoCode.Reviews.SessionFile.Read(sessionPath)!.Pid;
        await stop.CancelAsync();
        var exitCode = await run;

        address.ShouldContain("/reviews/");
        holder.ShouldBe(Environment.ProcessId);
        exitCode.ShouldBe(0);
    }

    private Task<int> RunAsync(params string[] args) => RunAsync(Ct, args);

    private Task<int> RunAsync(CancellationToken cancellationToken, params string[] args) =>
        ExoCodeCli.Create().Parse(args).InvokeAsync(new InvocationConfiguration { Output = TextWriter.Synchronized(output), Error = TextWriter.Synchronized(error) }, cancellationToken);

    private async Task<string> WaitForAddressAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            var printed = output.ToString().Trim();
            if (printed.Length > 0)
            {
                return printed;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException($"No address was printed. Errors: {error}");
    }
}
