using ExoCode.AzureDevOps;
using ExoCode.UnitTests.AzureDevOps;

namespace ExoCode.UnitTests.Support;

/// <summary>Answers Azure DevOps reads from set results and counts the calls; no az runs.</summary>
public sealed class FakeAzureDevOpsReader : IAzureDevOpsReader
{
    public static readonly AzureDevOpsPullRequest PullRequest = new(
        111709,
        "Cleanup: Remove the Application project",
        Fixtures.Inspection.PullRequestUrl(111709),
        false,
        "refs/heads/feature",
        "refs/heads/main",
        "Marc Talary",
        DateTimeOffset.Parse("2026-10-12T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture));

    private int lookups;
    private int threadReads;

    /// <summary>The state the pull request lookup ends in; <c>Ok</c> finds <see cref="PullRequest"/>.</summary>
    public AzureDevOpsState LookupState { get; set; } = AzureDevOpsState.Ok;

    /// <summary>The state reading iterations and threads ends in.</summary>
    public AzureDevOpsState ThreadsState { get; set; } = AzureDevOpsState.Ok;

    public AzureDevOpsIteration Iteration { get; set; } = new(3, "", "");

    public IReadOnlyList<AzureDevOpsThread> Threads { get; set; } = [];

    /// <summary>When set, thread reads wait for it to complete.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public int Lookups => Volatile.Read(ref lookups);

    public int ThreadReads => Volatile.Read(ref threadReads);

    public async Task<AzureDevOpsReadResult> ReadAsync(string repoRoot, string branch, CancellationToken cancellationToken)
    {
        var found = await FindPullRequestAsync(repoRoot, branch, cancellationToken);
        return await ReadThreadsAsync(found, cancellationToken);
    }

    public Task<AzureDevOpsReadResult> FindPullRequestAsync(string repoRoot, string branch, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref lookups);
        return Task.FromResult(LookupState switch
        {
            AzureDevOpsState.Ok => new AzureDevOpsReadResult(AzureDevOpsState.Ok, null, Fixtures.Inspection, PullRequest, null, []),
            AzureDevOpsState.NotAzureDevOps => AzureDevOpsReadResult.Failed(AzureDevOpsState.NotAzureDevOps, null),
            var state => AzureDevOpsReadResult.Failed(state, MessageOf(state), Fixtures.Inspection),
        });
    }

    public async Task<AzureDevOpsReadResult> ReadThreadsAsync(AzureDevOpsReadResult found, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref threadReads);
        if (Gate is { } gate)
        {
            await gate.Task;
        }

        return ThreadsState == AzureDevOpsState.Ok
            ? new AzureDevOpsReadResult(AzureDevOpsState.Ok, null, found.Repository, found.PullRequest, Iteration, Threads)
            : AzureDevOpsReadResult.Failed(ThreadsState, MessageOf(ThreadsState), found.Repository, found.PullRequest);
    }

    public static string MessageOf(AzureDevOpsState state) => state switch
    {
        AzureDevOpsState.AzMissing => "Install the Azure CLI to read from Azure DevOps.",
        AzureDevOpsState.ExtensionMissing => "Run az extension add --name azure-devops to read from Azure DevOps.",
        AzureDevOpsState.NotLoggedIn => "Run az login to read from Azure DevOps.",
        AzureDevOpsState.NoPullRequest => "No active pull request for this branch.",
        _ => "Azure DevOps did not answer within 30 seconds.",
    };

    /// <summary>A thread with one comment from Alex Reviewer, on head lines of <paramref name="commit"/> unless no file.</summary>
    public static AzureDevOpsThread Thread(
        int id,
        string? file,
        int? startLine,
        string? commit,
        AzureDevOpsSide? side = AzureDevOpsSide.Head,
        int? endLine = null,
        AzureDevOpsThreadStatus status = AzureDevOpsThreadStatus.Active,
        string body = "Name this after what it checks") =>
        new(
            id,
            status,
            $"{PullRequest.Url}?discussionId={id}",
            file,
            file is null || startLine is null ? null : side,
            startLine,
            endLine ?? startLine,
            file is null ? null : commit,
            file is null ? null : 3,
            [new AzureDevOpsComment(1, "Alex Reviewer", body, DateTimeOffset.Parse("2026-10-12T14:15:14Z", System.Globalization.CultureInfo.InvariantCulture), false)]);
}
