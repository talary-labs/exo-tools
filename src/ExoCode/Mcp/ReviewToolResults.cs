using System.ComponentModel;
using System.Text.Json.Serialization;
using ExoCode.AzureDevOps;
using ExoCode.Reviews;

namespace ExoCode.Mcp;

/// <summary>The active Azure DevOps pull request of a review's branch.</summary>
public sealed record PullRequestInfo(int Id, string Title, string Url)
{
    public static PullRequestInfo? Of(PullRequestSnapshot snapshot) =>
        snapshot.PullRequest is { } pullRequest ? new(pullRequest.Id, pullRequest.Title, pullRequest.Url) : null;
}

/// <summary>How the last Azure DevOps fetch went, so the agent can tell the developer to run <c>az login</c>.</summary>
/// <param name="State">One of <c>ok</c>, <c>not-azure-devops</c>, <c>az-missing</c>, <c>extension-missing</c>,
/// <c>not-logged-in</c>, <c>no-pull-request</c>, <c>error</c>.</param>
public sealed record AzureDevOpsInfo(string State, string? Message)
{
    public static AzureDevOpsInfo Of(PullRequestSnapshot snapshot) => new(snapshot.State.ToContractValue(), snapshot.Message);
}

/// <param name="ModeReason">Why the review shows committed code although the working tree was asked for, or null.</param>
/// <param name="WatchCommand">The command to run in the background; it ends when feedback is waiting.</param>
/// <param name="PointerLinkPattern">The address of a pointer link, with <c>{path}</c>, <c>{start}</c> and <c>{end}</c> to fill in.</param>
/// <param name="PageOpen">True when a review page is already open, so lines go in the chat as plain text.</param>
public sealed record OpenReviewResult(
    string ReviewId,
    string Url,
    string Branch,
    string Base,
    string Head,
    int FileCount,
    int OpenThreads,
    PullRequestInfo? PullRequest,
    AzureDevOpsInfo AzureDevOps,
    bool BrowserOpened,
    ReviewMode Mode,
    string? ModeReason,
    string WatchCommand,
    string PointerLinkPattern,
    bool PageOpen);

/// <param name="PageOpen">True when a review page is open and was offered the lines.</param>
public sealed record PointAtResult(string Url, bool PageOpen);

/// <summary>One step of an explanation the agent asks for.</summary>
public sealed record ExplainStep(
    [property: Description("Path of the file in the repo, with forward slashes.")] string File,
    [property: Description("First line, 1-based.")] int StartLine,
    [property: Description("Markdown shown under the lines, at most 1,000 characters.")] string Note,
    [property: Description("Last line. Defaults to startLine.")] int? EndLine = null,
    [property: Description("'head' for the branch side, 'base' for the default branch side.")] string? Side = null);

public sealed record RefreshResult(
    string ReviewId,
    string PreviousHead,
    string Head,
    int FileCount,
    IReadOnlyList<ChangedFileResult> ChangedFiles,
    IReadOnlyList<string> OutdatedThreads,
    PullRequestInfo? PullRequest,
    AzureDevOpsInfo AzureDevOps);

/// <param name="AzureDevOpsThreads">How many of the threads come from the Azure DevOps pull request.</param>
/// <param name="RequestHumanReview">True when the developer finished and asked for a human review of the pull request.</param>
/// <param name="CreatePullRequest">True when the developer finished and asked for a pull request to be opened for the branch.</param>
/// <param name="ReviewOutcome">The developer's verdict on someone else's pull request, given with the finish.</param>
/// <param name="NextSteps">What the agent does after close_review for what the developer asked with the finish.</param>
public sealed record StatusResult(
    string ReviewId,
    string Branch,
    string Head,
    int Viewed,
    int Total,
    int OpenDrafts,
    int SentBatches,
    int UndeliveredBatches,
    int OpenThreads,
    int ResolvedThreads,
    int OutdatedThreads,
    int AzureDevOpsThreads,
    bool Finished,
    bool Closed,
    bool PageConnected,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequestHumanReview = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CreatePullRequest = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReviewOutcome? ReviewOutcome = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextSteps = null);

public sealed record CloseResult(string ReviewId, bool Closed);
