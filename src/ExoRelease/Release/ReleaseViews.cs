using Exo.Platform.Conversations;

namespace ExoRelease.Release;

public sealed record StageView(
    string Key,
    string Id,
    string Name,
    int Column,
    string? Environment,
    bool IsEnvironment,
    StageState State,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    DateTimeOffset? WaitingSince,
    int? UsualMinutes,
    IReadOnlyList<string> Approvers,
    CoveredBy? CoveredBy,
    FailureClassification? Classification,
    bool Reopened);

/// <summary>A later run of a pipeline that also carries the change, named on its pipeline's lane.</summary>
/// <param name="Status">Where the run is, in plain words, such as "Passed" or "Running Staging Deployment".</param>
public sealed record LaterRun(int RunId, string BuildNumber, string Commit, string Url, string Status);

/// <summary>One pipeline's run on the map. A later run that also carries the change is kept for the banner and the notices; the page names it on its pipeline's lane.</summary>
/// <param name="AlsoIn">On a pipeline's own row, the later runs of it that also carry the change, oldest first.</param>
public sealed record MapRow(
    int RunId,
    int DefinitionId,
    string PipelineName,
    string Kind,
    string BuildNumber,
    string Commit,
    string Url,
    bool Later,
    bool PullRequest,
    IReadOnlyList<StageView> Stages,
    IReadOnlyList<LaterRun> AlsoIn);

public sealed record EnvironmentChip(string Environment, StageState State);

/// <summary>The large banner at the top of a watch: where the change is now, in plain words.</summary>
/// <param name="State">The stage state whose icon the banner shows, as the map's key draws it.</param>
/// <param name="Action">The one thing that moves the change on, when there is one.</param>
public sealed record StatusBanner(
    ContextLevel Level,
    StageState State,
    string Text,
    string? Detail,
    DateTimeOffset? Since,
    IReadOnlyList<EnvironmentChip> Environments,
    BannerAction? Action);

/// <param name="Kind"><c>link</c> opens <see cref="Url"/>; <c>log</c> shows a failed log; <c>follow-ups</c> goes to the follow-ups.</param>
public sealed record BannerAction(string Kind, string Label, string? Url = null, string? StageKey = null);

/// <summary>Something else that needs the developer, shown as a red strip under the banner.</summary>
public sealed record AttentionStrip(string Text, string StageKey, string Url);

public sealed record FollowUpView(string Id, string Outcome, string OutcomeLabel, string Text, bool ChangesThings, bool Confirmed, bool MayRun, string ProposedBy, bool Done, string? DoneNote);

public sealed record WatchView(
    string Id,
    string RepoId,
    string Commit,
    string Title,
    int? PullRequestId,
    string? PullRequestStatus,
    bool Stopped,
    bool Released,
    StatusBanner Banner,
    IReadOnlyList<AttentionStrip> Strips,
    IReadOnlyList<MapRow> Rows,
    IReadOnlyList<FollowUpView> FollowUps,
    string? PullRequestUrl = null);

/// <summary>A pipeline on the repo overview: its newest run as ticked chips.</summary>
public sealed record PipelineRow(
    int DefinitionId,
    string Name,
    string Kind,
    string Url,
    bool Watched,
    string? WatchId,
    int? RunId,
    string? BuildNumber,
    string? RunUrl,
    string? Commit,
    string? Branch,
    DateTimeOffset? QueuedAt,
    IReadOnlyList<StageView> Stages,
    ContextLevel Level,
    string StatusLine);

public sealed record WatchSummary(
    string Id, string Commit, string Title, int? PullRequestId, ContextLevel Level, string StatusLine, IReadOnlyList<EnvironmentChip> Environments, string? PullRequestUrl);

/// <summary>A repo as the Session tab shows it: the platform's context shape plus the watches in it.</summary>
public sealed record RepoContextView(
    string Id,
    string Kind,
    string Label,
    string Location,
    ContextLevel Level,
    string StatusLine,
    string RepoUrl,
    string DefaultBranch,
    string AzureDevOpsState,
    string? AzureDevOpsMessage,
    DateTimeOffset? FetchedAt,
    IReadOnlyList<WatchSummary> Watches);

/// <param name="Finished">True once the developer pressed Finish, while the agent wraps up.</param>
public sealed record SessionView(string SessionId, bool Closed, bool AgentWaiting, IReadOnlyList<RepoContextView> Contexts, bool Finished = false);

/// <summary>An earlier session's watches that are not stopped, for the engineer to bring into this session.</summary>
/// <param name="Running">True while another process still runs that session; its watches cannot be brought in then.</param>
public sealed record EarlierWatches(string SessionId, DateTime LastChanged, bool Running, IReadOnlyList<EarlierWatch> Watches);

public sealed record EarlierWatch(string Id, string Title, int? PullRequestId, string RepoName, string? PullRequestUrl);
