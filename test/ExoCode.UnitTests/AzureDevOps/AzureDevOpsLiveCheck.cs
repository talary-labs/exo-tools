using ExoCode.AzureDevOps;
using Microsoft.Extensions.Logging.Abstractions;
using ExoCode.Git;
using ExoCode.Reviews;

namespace ExoCode.UnitTests.AzureDevOps;

/// <summary>
/// Read-only checks against the real Azure DevOps through the real az, run by hand only. They expect a clone of
/// Contoso.Cargo.Inspection in %TEMP%\exocode-ado with its real origin and the pull requests' source branches.
/// </summary>
public sealed class AzureDevOpsLiveCheck
{
    private static readonly string Clone = Path.Combine(Path.GetTempPath(), "exocode-ado");

    [Fact(Explicit = true)]
    public async Task ReadActivePullRequest111709()
    {
        // Arrange
        var reader = new AzureDevOpsReader(new GitRunner(), new AzureDevOpsClient(new AzureDevOpsWebApi(new AzCliCredentials(new AzRunner()))));

        // Act
        var result = await reader.ReadAsync(Clone, "254427-remove-application-project", TestContext.Current.CancellationToken);

        // Assert
        Write(result);
        result.State.ShouldBe(AzureDevOpsState.Ok);
        result.PullRequest.ShouldNotBeNull().Id.ShouldBe(111709);
        result.Threads.ShouldBeEmpty();
    }

    [Fact(Explicit = true)]
    public async Task ReadCompletedPullRequest110096()
    {
        // Arrange
        var reader = new AzureDevOpsReader(new GitRunner(), new AzureDevOpsClient(new AzureDevOpsWebApi(new AzCliCredentials(new AzRunner()))));
        var client = new AzureDevOpsClient(new AzureDevOpsWebApi(new AzCliCredentials(new AzRunner())));

        // Act
        var branchResult = await reader.ReadAsync(Clone, "253147-launch-terms-design", TestContext.Current.CancellationToken);
        var repository = branchResult.Repository.ShouldNotBeNull();
        var iterations = await client.GetIterationsAsync(repository, 110096, TestContext.Current.CancellationToken);
        var threads = await client.GetThreadsAsync(repository, 110096, iterations, TestContext.Current.CancellationToken);

        // Assert
        Write(branchResult);
        foreach (var thread in threads)
        {
            System.Console.Error.WriteLine(
                $"{thread.Id} {thread.Status} {thread.File}:{thread.StartLine}-{thread.EndLine} it{thread.Iteration} " +
                $"{thread.Commit?[..8]} {thread.Comments.Count} comments, first by {thread.Comments[0].Author} bot={thread.Comments[0].IsBot}: " +
                thread.Comments[0].Body.Split('\n')[0]);
        }

        branchResult.State.ShouldBe(AzureDevOpsState.NoPullRequest);
        threads.Count.ShouldBe(11);
    }

    /// <summary>
    /// Places the inline threads of completed pull request 110096 on its last iteration in a clone at
    /// %TEMP%\exocode-m3, fetching the iteration commits read-only from origin.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task PlaceTheThreadsOfCompletedPullRequest110096()
    {
        // Arrange
        var clone = Path.Combine(Path.GetTempPath(), "exocode-m3");
        var ct = TestContext.Current.CancellationToken;
        var gitRunner = new GitRunner();
        var git = new GitReader(gitRunner);
        var client = new AzureDevOpsClient(new AzureDevOpsWebApi(new AzCliCredentials(new AzRunner())));
        var repository = AzureDevOpsRemote.Parse(await gitRunner.RunAsync(clone, ["remote", "get-url", "origin"], ct)).ShouldNotBeNull();
        var iterations = await client.GetIterationsAsync(repository, 110096, ct);
        var threads = await client.GetThreadsAsync(repository, 110096, iterations, ct);
        var latest = iterations[^1];
        var snapshot = new ReviewSnapshot(
            "Contoso.Cargo.Inspection", clone.Replace('\\', '/'), "pr-110096", "main", "origin/main",
            latest.CommonCommit, latest.SourceCommit, false, 0, []);
        var placer = new PullRequestThreadPlacer(
            git,
            new ThreadReanchorer(git, TimeProvider.System, NullLogger<ThreadReanchorer>.Instance),
            NullLogger<PullRequestThreadPlacer>.Instance);

        // Act
        var placed = await placer.PlaceAsync(snapshot, threads, fetchMissing: true, ct);

        // Assert
        foreach (var thread in placed)
        {
            System.Console.Error.WriteLine(
                $"{thread.Thread.Id} it{thread.Thread.Iteration} {thread.File} {thread.Side} reported {thread.Anchor?.StartLine} " +
                $"now {thread.Position?.StartLine} outdated={thread.Outdated} overview={thread.Overview} code={thread.Anchor?.Code?.Trim()}");
        }

        placed.Where(thread => thread.Side is not null).ShouldAllBe(thread => thread.Anchor!.Code != null);
        placed.Where(thread => thread.Thread.Iteration == latest.Id && thread.Side is not null).ShouldAllBe(thread => !thread.Outdated);
    }

    private static void Write(AzureDevOpsReadResult result) =>
        System.Console.Error.WriteLine(
            $"{result.State.ToContractValue()} {result.Message} PR {result.PullRequest?.Id} {result.PullRequest?.Url} " +
            $"iteration {result.Iteration?.Id} {result.Iteration?.SourceCommit} threads {result.Threads.Count}");

    /// <summary>Times one pull request read through the old az commands and through the web API, read-only.</summary>
    [Fact(Explicit = true)]
    public async Task TimeAPullRequestReadThroughAzAndThroughTheWebApi()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var repository = Fixtures.Inspection;
        const string branch = "campaign/246676-pr-spn";
        var az = new AzRunner();
        var client = new AzureDevOpsClient(new AzureDevOpsWebApi(new AzCliCredentials(az)));

        // Act
        var viaAz = System.Diagnostics.Stopwatch.StartNew();
        foreach (var arguments in (string[][])
        [
            ["repos", "pr", "list", "--organization", repository.OrganizationUrl, "--project", repository.Project,
                "--repository", repository.Repository, "--source-branch", branch, "--status", "active", "--top", "10", "--output", "json"],
            ["devops", "invoke", "--organization", repository.OrganizationUrl, "--area", "git", "--resource", "pullRequestIterations",
                "--route-parameters", $"project={repository.Project}", $"repositoryId={repository.Repository}", "pullRequestId=111456",
                "--http-method", "GET", "--api-version", "7.1", "--output", "json"],
            ["devops", "invoke", "--organization", repository.OrganizationUrl, "--area", "git", "--resource", "pullRequestThreads",
                "--route-parameters", $"project={repository.Project}", $"repositoryId={repository.Repository}", "pullRequestId=111456",
                "--http-method", "GET", "--api-version", "7.1", "--output", "json"],
        ])
        {
            await CliWrap.Cli.Wrap(az.Executable!.FileName).WithArguments([.. az.Executable.LeadingArguments, .. arguments])
                .WithValidation(CliWrap.CommandResultValidation.None).ExecuteAsync(ct);
        }

        viaAz.Stop();
        var firstWeb = System.Diagnostics.Stopwatch.StartNew();
        var pullRequest = (await client.FindActivePullRequestAsync(repository, branch, ct)).ShouldNotBeNull();
        var iterations = await client.GetIterationsAsync(repository, pullRequest.Id, ct);
        var threads = await client.GetThreadsAsync(repository, pullRequest.Id, iterations, ct);
        firstWeb.Stop();
        var laterWeb = System.Diagnostics.Stopwatch.StartNew();
        await client.FindActivePullRequestAsync(repository, branch, ct);
        await client.GetIterationsAsync(repository, pullRequest.Id, ct);
        await client.GetThreadsAsync(repository, pullRequest.Id, iterations, ct);
        laterWeb.Stop();

        // Assert
        System.Console.Error.WriteLine(
            $"az: {viaAz.Elapsed.TotalSeconds:0.0} s, web API with sign-in: {firstWeb.Elapsed.TotalSeconds:0.0} s, " +
            $"web API afterwards: {laterWeb.Elapsed.TotalSeconds:0.00} s, {threads.Count} threads");
        pullRequest.Id.ShouldBe(111456);
    }
}
