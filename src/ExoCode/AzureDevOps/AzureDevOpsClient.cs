using System.Collections.Concurrent;

namespace ExoCode.AzureDevOps;

/// <summary>The read-only web API calls behind a pull request and its threads. Failures throw <see cref="AzureDevOpsException"/>.</summary>
public sealed class AzureDevOpsClient(IAzureDevOpsWebApi api)
{
    public const string ApiVersion = "7.1";

    private readonly ConcurrentDictionary<string, string> signedInUsers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The identity id of the signed-in user in the repo's organization, or null when Azure DevOps gives none.</summary>
    public async Task<string?> GetSignedInUserIdAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken)
    {
        if (signedInUsers.TryGetValue(repository.OrganizationUrl, out var known))
        {
            return known;
        }

        var json = await api.GetAsync(new Uri($"{repository.OrganizationUrl}/_apis/connectionData"), cancellationToken);
        var id = AzureDevOpsReads.Parse(() => AzureDevOpsJson.ParseAuthenticatedUserId(json));
        if (id is not null)
        {
            signedInUsers[repository.OrganizationUrl] = id;
        }

        return id;
    }

    /// <summary>The newest active pull request from <paramref name="branch"/>, or null when there is none.</summary>
    public async Task<AzureDevOpsPullRequest?> FindActivePullRequestAsync(
        AzureDevOpsRepository repository,
        string branch,
        CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(
            Url(repository, "pullrequests", $"searchCriteria.sourceRefName={Escape($"refs/heads/{branch}")}", "searchCriteria.status=active", "$top=10"),
            cancellationToken);
        return AzureDevOpsReads.Parse(() => AzureDevOpsJson.ParseNewestPullRequest(json, repository));
    }

    /// <summary>Every iteration of the pull request, oldest first.</summary>
    public async Task<IReadOnlyList<AzureDevOpsIteration>> GetIterationsAsync(
        AzureDevOpsRepository repository,
        int pullRequestId,
        CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(Url(repository, $"pullRequests/{pullRequestId}/iterations"), cancellationToken);
        var iterations = AzureDevOpsReads.Parse(() => AzureDevOpsJson.ParseIterations(json));
        return iterations.Count > 0
            ? iterations
            : throw new AzureDevOpsException(AzureDevOpsState.Error, $"Pull request {pullRequestId} has no iterations.");
    }

    /// <summary>The pull request's comment threads, with positions tracked to its latest iteration where Azure DevOps can.</summary>
    public async Task<IReadOnlyList<AzureDevOpsThread>> GetThreadsAsync(
        AzureDevOpsRepository repository,
        int pullRequestId,
        IReadOnlyList<AzureDevOpsIteration> iterations,
        CancellationToken cancellationToken)
    {
        var latest = iterations.Max(iteration => iteration.Id);

        // Azure DevOps only tracks positions to $iteration when $baseIteration is given as well.
        var json = await api.GetAsync(
            Url(repository, $"pullRequests/{pullRequestId}/threads", $"$iteration={latest}", "$baseIteration=0"),
            cancellationToken);
        return AzureDevOpsReads.Parse(() => AzureDevOpsJson.ParseThreads(json, iterations, repository.PullRequestUrl(pullRequestId)));
    }

    /// <summary>The web API address of <paramref name="path"/> under the repo, with the API version last.</summary>
    public static Uri Url(AzureDevOpsRepository repository, string path, params string[] query) =>
        new($"{repository.OrganizationUrl}/{Escape(repository.Project)}/_apis/git/repositories/{Escape(repository.Repository)}/{path}"
            + $"?{string.Join('&', [.. query, $"api-version={ApiVersion}"])}");

    private static string Escape(string value) => Uri.EscapeDataString(value);

}
