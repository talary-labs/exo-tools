using System.Text.Json.Serialization;
using ExoCode.AzureDevOps;

namespace ExoCode.Reviews;

/// <param name="IsBot">Set on Azure DevOps comments only.</param>
public sealed record AuthorView(
    string Kind,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? IsBot = null)
{
    public static AuthorView Of(CommentAuthor author) =>
        author == CommentAuthor.Agent ? new("agent", "Agent") : new("developer", "You");
}

/// <param name="State"><c>draft</c>, <c>sent</c>, or <c>published</c> for an Azure DevOps comment.</param>
/// <param name="Commit">Null for an Azure DevOps comment.</param>
/// <param name="ReplyTo">What a thread's first comment answers, such as an agent note; left out otherwise.</param>
public sealed record CommentView(
    string Id,
    AuthorView Author,
    string Body,
    string State,
    string? Commit,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReplyTo? ReplyTo = null)
{
    public const string DraftState = "draft";

    [JsonIgnore]
    public bool IsDraft => State == DraftState;

    public static CommentView Of(ReviewComment comment) => new(
        comment.Id,
        AuthorView.Of(comment.Author),
        comment.Body,
        comment.State == CommentState.Draft ? DraftState : "sent",
        comment.Commit,
        comment.CreatedAt,
        comment.UpdatedAt,
        comment.ReplyTo);

    public static CommentView Of(int adoThreadId, AzureDevOpsComment comment)
    {
        var at = comment.PublishedAt.UtcDateTime;
        return new(
            ThreadViews.AdoCommentId(adoThreadId, comment.Id),
            new AuthorView("azure-devops", comment.Author, comment.IsBot),
            comment.Body,
            "published",
            null,
            at,
            at);
    }
}

/// <param name="Code">Null when the lines could not be read, for an Azure DevOps thread whose commit is missing locally.</param>
public sealed record AnchorView(string Commit, string File, int StartLine, int EndLine, string? Code);

/// <summary>A thread as the review page sees it; the lines are null once the thread is outdated.</summary>
/// <param name="Side">Null for an Azure DevOps thread without lines.</param>
/// <param name="Anchor">Null for an Azure DevOps thread without lines.</param>
/// <param name="Overview">True for Azure DevOps threads without lines or outdated, which the Pull Request tab lists.</param>
/// <param name="Notice">Why an Azure DevOps thread shows only its local comments, if it does.</param>
public sealed record ThreadView(
    string Id,
    string Source,
    int? AdoThreadId,
    string? AdoStatus,
    string? Url,
    string? File,
    string? Side,
    int? StartLine,
    int? EndLine,
    AnchorView? Anchor,
    bool Outdated,
    bool Overview,
    bool Resolved,
    string? Notice,
    IReadOnlyList<CommentView> Comments)
{
    public const string NoLongerInPullRequest = "No longer in the pull request";

    /// <summary>Hidden by the developer from the Done list and the code.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Dismissed { get; init; }

    public static ThreadView Of(ReviewThread thread) => new(
        thread.Id,
        thread.Source,
        null,
        null,
        null,
        thread.File,
        SideName(thread.Side),
        thread.Position?.StartLine,
        thread.Position?.EndLine,
        new AnchorView(thread.Anchor.Commit, thread.Anchor.File, thread.Anchor.StartLine, thread.Anchor.EndLine, thread.Anchor.Code),
        thread.Outdated,
        false,
        thread.Resolved,
        null,
        [.. thread.Comments.Select(CommentView.Of)]);

    /// <summary>True for an Azure DevOps status that folds the thread like a resolved one.</summary>
    [JsonIgnore]
    public bool Folded => AdoStatus is "fixed" or "wontFix" or "closed" or "byDesign";

    /// <summary>Neither resolved in ExoCode nor closed in Azure DevOps.</summary>
    [JsonIgnore]
    public bool Open => !Resolved && !Folded;

    /// <summary>True when the developer has a comment in the thread not yet sent.</summary>
    [JsonIgnore]
    public bool HasDrafts => Comments.Any(comment => comment.IsDraft);

    public static string SideName(ReviewSide side) => side == ReviewSide.Base ? "base" : "head";
}

/// <summary>Who wrote the comment a feedback comment answers.</summary>
/// <param name="Source"><c>exocode</c> or <c>azure-devops</c>; <c>agent-note</c> on threads saved by older versions.</param>
/// <param name="Author"><c>Agent</c>, <c>You</c>, or the Azure DevOps display name.</param>
public sealed record ReplyTo(string Source, string Author, string Body);

/// <summary>A sent comment with enough context that the agent need not open the file.</summary>
/// <param name="Lines">First and last line, in <paramref name="Commit"/>.</param>
/// <param name="ReplyTo">The comment just before this one in its thread; for a thread's first comment, what it answers, if any.</param>
/// <param name="ThreadUrl">The Azure DevOps discussion address for an Azure DevOps thread, otherwise null.</param>
/// <param name="WorkingTree">True when the comment's thread was written on uncommitted code; left out otherwise.</param>
public sealed record FeedbackComment(
    string ThreadId,
    string CommentId,
    string? File,
    string? Side,
    int[]? Lines,
    string? Commit,
    string? Code,
    string Body,
    bool Outdated,
    ReplyTo? ReplyTo,
    string? ThreadUrl = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? WorkingTree = null);

public sealed record SendResult(string BatchId, int CommentCount);

/// <param name="SentComments">How many drafts were sent with the finish.</param>
public sealed record FinishResult(
    DateTime FinishedAt,
    string Head,
    int SentComments,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequestHumanReview = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CreatePullRequest = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReviewOutcome? ReviewOutcome = null)
{
    public static FinishResult Of(DateTime finishedAt, string head, int sentComments, FinishChoices choices) =>
        new(finishedAt, head, sentComments, choices.RequestHumanReview, choices.CreatePullRequest, choices.Outcome);
}

/// <param name="Note">Why the thread stayed open although the agent asked to resolve it.</param>
public sealed record AgentReplyResult(
    string ThreadId,
    string CommentId,
    bool Resolved,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Note = null);

/// <param name="Status"><c>added</c>, <c>modified</c>, <c>deleted</c>, <c>renamed</c> or <c>removed-from-review</c>.</param>
public sealed record ChangedFileResult(string Path, string Status);
