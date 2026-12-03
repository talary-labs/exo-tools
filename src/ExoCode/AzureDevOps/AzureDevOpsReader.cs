using ExoCode.Git;

namespace ExoCode.AzureDevOps;

/// <summary>Reads the Azure DevOps pull request of a branch and its comment threads.</summary>
public interface IAzureDevOpsReader
{
    /// <summary>
    /// Finds the branch's active pull request and reads its threads. Never throws for an Azure DevOps or az
    /// failure: the result's state says what went wrong.
    /// </summary>
    Task<AzureDevOpsReadResult> ReadAsync(string repoRoot, string branch, CancellationToken cancellationToken);

    /// <summary>
    /// Finds the branch's active pull request without reading its threads: <c>ok</c> with no iteration when one
    /// is found. Never throws for an Azure DevOps or az failure.
    /// </summary>
    Task<AzureDevOpsReadResult> FindPullRequestAsync(string repoRoot, string branch, CancellationToken cancellationToken);

    /// <summary>Reads the latest iteration and the threads of the pull request <paramref name="found"/> holds.</summary>
    Task<AzureDevOpsReadResult> ReadThreadsAsync(AzureDevOpsReadResult found, CancellationToken cancellationToken);
}

public sealed class AzureDevOpsReader(GitRunner git, AzureDevOpsClient client) : IAzureDevOpsReader
{
    /// <inheritdoc/>
    public async Task<AzureDevOpsReadResult> ReadAsync(string repoRoot, string branch, CancellationToken cancellationToken)
    {
        var found = await FindPullRequestAsync(repoRoot, branch, cancellationToken);
        return found.State == AzureDevOpsState.Ok ? await ReadThreadsAsync(found, cancellationToken) : found;
    }

    /// <inheritdoc/>
    public async Task<AzureDevOpsReadResult> FindPullRequestAsync(
        string repoRoot, string branch, CancellationToken cancellationToken)
    {
        var repository = await FindRepositoryAsync(repoRoot, cancellationToken);
        if (repository is null)
        {
            return AzureDevOpsReadResult.Failed(AzureDevOpsState.NotAzureDevOps, null);
        }

        try
        {
            var pullRequest = await client.FindActivePullRequestAsync(repository, branch, cancellationToken);
            return pullRequest is null
                ? AzureDevOpsReadResult.Failed(AzureDevOpsState.NoPullRequest, "No active pull request for this branch.", repository)
                : new AzureDevOpsReadResult(
                    AzureDevOpsState.Ok, null, repository, await WithAuthorAsync(repository, pullRequest, cancellationToken), null, []);
        }
        catch (AzureDevOpsException exception)
        {
            return AzureDevOpsReadResult.Failed(exception.State, exception.Message, repository);
        }
    }

    /// <inheritdoc/>
    public async Task<AzureDevOpsReadResult> ReadThreadsAsync(AzureDevOpsReadResult found, CancellationToken cancellationToken)
    {
        if (found is not { State: AzureDevOpsState.Ok, Repository: { } repository, PullRequest: { } pullRequest })
        {
            return found;
        }

        AzureDevOpsIteration? iteration = null;
        try
        {
            var iterations = await client.GetIterationsAsync(repository, pullRequest.Id, cancellationToken);
            iteration = iterations[^1];
            var threads = await client.GetThreadsAsync(repository, pullRequest.Id, iterations, cancellationToken);
            return new AzureDevOpsReadResult(AzureDevOpsState.Ok, null, repository, pullRequest, iteration, threads);
        }
        catch (AzureDevOpsException exception)
        {
            return AzureDevOpsReadResult.Failed(exception.State, exception.Message, repository, pullRequest, iteration);
        }
    }

    /// <summary>The pull request with whether the signed-in user opened it; unknown when that cannot be read.</summary>
    private async Task<AzureDevOpsPullRequest> WithAuthorAsync(
        AzureDevOpsRepository repository, AzureDevOpsPullRequest pullRequest, CancellationToken cancellationToken)
    {
        if (pullRequest.CreatedById is null)
        {
            return pullRequest;
        }

        try
        {
            var me = await client.GetSignedInUserIdAsync(repository, cancellationToken);
            return me is null
                ? pullRequest
                : pullRequest with { CreatedByMe = string.Equals(me, pullRequest.CreatedById, StringComparison.OrdinalIgnoreCase) };
        }
        catch (AzureDevOpsException)
        {
            return pullRequest;
        }
    }

    private async Task<AzureDevOpsRepository?> FindRepositoryAsync(string repoRoot, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(repoRoot, ["remote", "get-url", GitReader.Remote], cancellationToken);
        return result.Succeeded ? AzureDevOpsRemote.Parse(result.StandardOutput) : null;
    }
}
