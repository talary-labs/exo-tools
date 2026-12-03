namespace ExoRelease.AzureDevOps;

/// <summary>The repo as Azure DevOps knows it: its id, which pipelines are listed by, and its default branch.</summary>
public sealed record RepoInfo(string Id, string Name, string DefaultBranch);

/// <summary>A pipeline whose YAML lives in the repo.</summary>
public sealed record PipelineDefinition(int Id, string Name, string Path, string Url);

/// <summary>One run of a pipeline.</summary>
/// <param name="Reason">Why it ran, as Azure DevOps says it, such as <c>pullRequest</c> or <c>individualCI</c>.</param>
/// <param name="PullRequestId">The pull request a validation run is for, null for other runs.</param>
/// <param name="Message">The commit message of a continuous integration run, as Azure DevOps gives it.</param>
/// <param name="TriggeredByRunId">The run whose completion started this one through a pipeline trigger, null for other runs.</param>
public sealed record PipelineRun(
    int Id,
    int DefinitionId,
    string DefinitionName,
    string BuildNumber,
    string Status,
    string? Result,
    string Reason,
    string SourceBranch,
    string SourceVersion,
    int? PullRequestId,
    DateTimeOffset QueueTime,
    DateTimeOffset? StartTime,
    DateTimeOffset? FinishTime,
    string Url,
    string? Message = null,
    int? TriggeredByRunId = null)
{
    /// <summary>A scheduled run picks up whatever is on the branch, so it never counts as releasing a change.</summary>
    public bool Scheduled => Reason == "schedule";

    public bool Completed => Status == "completed";
}

/// <summary>A record of a run's timeline: a stage, a job, a task or a check before a stage.</summary>
public sealed record TimelineRecord(
    string Id,
    string? ParentId,
    string Type,
    string Name,
    string? Identifier,
    string State,
    string? Result,
    int? Order,
    DateTimeOffset? StartTime,
    DateTimeOffset? FinishTime,
    int? LogId);

/// <summary>A deployment waiting for a person to approve it.</summary>
public sealed record PendingApproval(string Id, int DefinitionId, int RunId, DateTimeOffset CreatedOn, IReadOnlyList<string> Approvers);

/// <summary>A pull request, read to find the commit it merged.</summary>
public sealed record PullRequestInfo(int Id, string Title, string Status, string? MergeCommit, string Url);
