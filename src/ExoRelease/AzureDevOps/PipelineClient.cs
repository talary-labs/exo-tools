using System.Globalization;

namespace ExoRelease.AzureDevOps;

/// <summary>The GET calls behind a repo's pipelines. It never writes to Azure DevOps.</summary>
public interface IPipelineClient
{
    Task<RepoInfo> GetRepoAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken);

    Task<IReadOnlyList<PipelineDefinition>> GetDefinitionsAsync(AzureDevOpsRepository repository, string repositoryId, CancellationToken cancellationToken);

    /// <summary>The newest runs of each pipeline, on any branch, newest first.</summary>
    Task<IReadOnlyList<PipelineRun>> GetRunsAsync(AzureDevOpsRepository repository, IReadOnlyList<int> definitionIds, int perDefinition, CancellationToken cancellationToken);

    /// <summary>The newest validation runs of a pull request, which can be older than the newest runs of their pipeline.</summary>
    Task<IReadOnlyList<PipelineRun>> GetPullRequestRunsAsync(AzureDevOpsRepository repository, IReadOnlyList<int> definitionIds, int pullRequestId, CancellationToken cancellationToken);

    /// <summary>The project's runs that another run's completion started, queued since <paramref name="since"/>, newest first.</summary>
    Task<IReadOnlyList<PipelineRun>> GetTriggeredRunsAsync(AzureDevOpsRepository repository, DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyList<TimelineRecord>> GetTimelineAsync(AzureDevOpsRepository repository, int runId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PendingApproval>> GetPendingApprovalsAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetLogAsync(AzureDevOpsRepository repository, int runId, int logId, CancellationToken cancellationToken);

    Task<PullRequestInfo> GetPullRequestAsync(AzureDevOpsRepository repository, int pullRequestId, CancellationToken cancellationToken);
}

public sealed class PipelineClient(IAzureDevOpsWebApi api) : IPipelineClient
{
    public const string ApiVersion = "7.1";

    /// <summary>How many of the project's triggered runs one read returns.</summary>
    public const int TriggeredRunsRead = 100;

    public async Task<RepoInfo> GetRepoAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(ProjectUrl(repository, $"git/repositories/{Escape(repository.Repository)}"), cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseRepo(json));
    }

    public async Task<IReadOnlyList<PipelineDefinition>> GetDefinitionsAsync(
        AzureDevOpsRepository repository, string repositoryId, CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(ProjectUrl(repository, "build/definitions", $"repositoryId={repositoryId}", "repositoryType=TfsGit"), cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseDefinitions(json));
    }

    public async Task<IReadOnlyList<PipelineRun>> GetRunsAsync(
        AzureDevOpsRepository repository, IReadOnlyList<int> definitionIds, int perDefinition, CancellationToken cancellationToken)
    {
        if (definitionIds.Count == 0)
        {
            return [];
        }

        var json = await api.GetAsync(
            ProjectUrl(
                repository,
                "build/builds",
                $"definitions={string.Join(',', definitionIds)}",
                $"maxBuildsPerDefinition={perDefinition}",
                "queryOrder=queueTimeDescending"),
            cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseRuns(json));
    }

    public async Task<IReadOnlyList<PipelineRun>> GetPullRequestRunsAsync(
        AzureDevOpsRepository repository, IReadOnlyList<int> definitionIds, int pullRequestId, CancellationToken cancellationToken)
    {
        if (definitionIds.Count == 0)
        {
            return [];
        }

        var json = await api.GetAsync(
            ProjectUrl(
                repository,
                "build/builds",
                $"definitions={string.Join(',', definitionIds)}",
                $"branchName={Escape($"refs/pull/{pullRequestId}/merge")}",
                "$top=3",
                "queryOrder=queueTimeDescending"),
            cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseRuns(json));
    }

    public async Task<IReadOnlyList<PipelineRun>> GetTriggeredRunsAsync(AzureDevOpsRepository repository, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(
            ProjectUrl(
                repository,
                "build/builds",
                "reasonFilter=resourceTrigger",
                $"minTime={Escape(since.UtcDateTime.ToString("o", CultureInfo.InvariantCulture))}",
                $"$top={TriggeredRunsRead}",
                "queryOrder=queueTimeDescending"),
            cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseRuns(json));
    }

    public async Task<IReadOnlyList<TimelineRecord>> GetTimelineAsync(AzureDevOpsRepository repository, int runId, CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(ProjectUrl(repository, $"build/builds/{runId}/timeline"), cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseTimeline(json));
    }

    public async Task<IReadOnlyList<PendingApproval>> GetPendingApprovalsAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(ProjectUrl(repository, "pipelines/approvals", "state=pending", "$expand=steps"), cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseApprovals(json));
    }

    public async Task<IReadOnlyList<string>> GetLogAsync(AzureDevOpsRepository repository, int runId, int logId, CancellationToken cancellationToken)
    {
        var body = await api.GetAsync(ProjectUrl(repository, $"build/builds/{runId}/logs/{logId}"), cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParseLog(body));
    }

    public async Task<PullRequestInfo> GetPullRequestAsync(AzureDevOpsRepository repository, int pullRequestId, CancellationToken cancellationToken)
    {
        var json = await api.GetAsync(
            ProjectUrl(repository, $"git/repositories/{Escape(repository.Repository)}/pullrequests/{pullRequestId}"), cancellationToken);
        return AzureDevOpsReads.Parse(() => PipelineJson.ParsePullRequest(json, repository.WebUrl));
    }

    /// <summary>The project's web API address of <paramref name="path"/>, with the API version last.</summary>
    public static Uri ProjectUrl(AzureDevOpsRepository repository, string path, params string[] query) =>
        new($"{repository.OrganizationUrl}/{Escape(repository.Project)}/_apis/{path}?{string.Join('&', [.. query, $"api-version={ApiVersion}"])}");

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
