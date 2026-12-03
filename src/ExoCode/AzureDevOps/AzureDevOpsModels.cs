namespace ExoCode.AzureDevOps;

/// <summary>An Azure DevOps thread status; anything Azure DevOps adds later reads as <see cref="Unknown"/>.</summary>
public enum AzureDevOpsThreadStatus
{
    Active,
    Fixed,
    WontFix,
    Closed,
    ByDesign,
    Pending,
    Unknown,
}

/// <summary>The side of the diff a thread's lines refer to.</summary>
public enum AzureDevOpsSide
{
    /// <summary>The pull request's source branch.</summary>
    Head,

    /// <summary>The common commit the pull request is compared against.</summary>
    Base,
}

public static class AzureDevOpsContractValues
{
    /// <summary>The status as the HTTP contract spells it, for example <c>wontFix</c>.</summary>
    public static string ToContractValue(this AzureDevOpsThreadStatus status) => status switch
    {
        AzureDevOpsThreadStatus.Active => "active",
        AzureDevOpsThreadStatus.Fixed => "fixed",
        AzureDevOpsThreadStatus.WontFix => "wontFix",
        AzureDevOpsThreadStatus.Closed => "closed",
        AzureDevOpsThreadStatus.ByDesign => "byDesign",
        AzureDevOpsThreadStatus.Pending => "pending",
        _ => "unknown",
    };
}

/// <summary>An active pull request whose source is the reviewed branch.</summary>
/// <param name="CreatedById">The Azure DevOps identity id of the author, null when not given.</param>
/// <param name="CreatedByMe">True when the signed-in user opened it, null when that is not known.</param>
public sealed record AzureDevOpsPullRequest(
    int Id,
    string Title,
    string Url,
    bool IsDraft,
    string SourceRefName,
    string TargetRefName,
    string CreatedBy,
    DateTimeOffset CreationDate,
    string? Description = null,
    string? CreatedById = null,
    bool? CreatedByMe = null);

/// <summary>One push to a pull request: its source commit and the commit it is compared against.</summary>
public sealed record AzureDevOpsIteration(int Id, string SourceCommit, string CommonCommit);

/// <summary>A text comment kept from an Azure DevOps thread.</summary>
public sealed record AzureDevOpsComment(int Id, string Author, string Body, DateTimeOffset PublishedAt, bool IsBot);

/// <summary>
/// A pull request thread holding at least one text comment. <see cref="File"/> is null for a thread on the
/// pull request as a whole; <see cref="Side"/> is null for a thread on a whole file.
/// </summary>
/// <param name="Commit">The commit <see cref="StartLine"/> and <see cref="EndLine"/> refer to, null without a file.</param>
/// <param name="Iteration">The iteration whose diff the lines refer to, null without a file.</param>
public sealed record AzureDevOpsThread(
    int Id,
    AzureDevOpsThreadStatus Status,
    string Url,
    string? File,
    AzureDevOpsSide? Side,
    int? StartLine,
    int? EndLine,
    string? Commit,
    int? Iteration,
    IReadOnlyList<AzureDevOpsComment> Comments);

/// <summary>
/// What was read for a branch. <see cref="PullRequest"/> and <see cref="Iteration"/> are kept when a later
/// call fails, so the state can be an error while the pull request is still known.
/// </summary>
public sealed record AzureDevOpsReadResult(
    AzureDevOpsState State,
    string? Message,
    AzureDevOpsRepository? Repository,
    AzureDevOpsPullRequest? PullRequest,
    AzureDevOpsIteration? Iteration,
    IReadOnlyList<AzureDevOpsThread> Threads)
{
    public static AzureDevOpsReadResult Failed(
        AzureDevOpsState state,
        string? message,
        AzureDevOpsRepository? repository = null,
        AzureDevOpsPullRequest? pullRequest = null,
        AzureDevOpsIteration? iteration = null) =>
        new(state, message, repository, pullRequest, iteration, []);
}

