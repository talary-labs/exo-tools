using System.Text.Json.Serialization;

namespace Exo.Platform.Conversations;

public enum CommentState
{
    Draft,
    Sent,
}

public static class AuthorKinds
{
    public const string Developer = "developer";
    public const string Agent = "agent";
}

/// <summary>What a thread is about, as it read when the thread started, so the thread reads on its own anywhere.</summary>
/// <param name="Title">The anchor's name, such as "Deploy to Prod".</param>
/// <param name="Subtitle">Where the anchor sits, such as "CI/CD · run 2026.10.23.4".</param>
/// <param name="Detail">More facts, one per line, such as the stage's state.</param>
public sealed record AnchorSnapshot(string Title, string? Subtitle = null, string? Detail = null);

public sealed class ConversationComment
{
    public required string Id { get; init; }

    public required string AuthorKind { get; init; }

    public required string AuthorName { get; init; }

    public required string Body { get; set; }

    public CommentState State { get; set; }

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BatchId { get; set; }
}

/// <summary>A thread anchored to one item a tool shows; it belongs to one context for its whole life.</summary>
public sealed class ConversationThread
{
    public required string Id { get; init; }

    public required string ContextId { get; init; }

    /// <summary>What kind of item the thread is on, such as <c>stage</c>; the page picks the anchor's look from it.</summary>
    public required string ItemType { get; init; }

    /// <summary>Which item, in the tool's own terms, such as <c>run/4812/stage/Deploy_Prod</c>.</summary>
    public required string ItemRef { get; init; }

    public required AnchorSnapshot Anchor { get; init; }

    public bool Resolved { get; set; }

    public bool Dismissed { get; set; }

    public List<ConversationComment> Comments { get; init; } = [];
}

/// <summary>Drafts the developer sent together; the agent receives each batch exactly once.</summary>
public sealed class FeedbackBatch
{
    public required string Id { get; init; }

    public DateTime CreatedAt { get; init; }

    public List<string> CommentIds { get; init; } = [];

    public DateTime? DeliveredAt { get; set; }
}

/// <summary>Something a tool tells the agent without the developer writing it, such as a stage that failed.</summary>
/// <param name="Kind">The tool's word for it, such as <c>stage-failed</c>.</param>
/// <param name="Body">Markdown for the agent, such as the follow-up to do and the tail of a log.</param>
public sealed class AgentNotice
{
    public required string Id { get; init; }

    public required string ContextId { get; init; }

    public required string Kind { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? DeliveredAt { get; set; }
}

/// <summary>The saved conversation of a tool: threads, sent batches and notices.</summary>
public sealed class ConversationState
{
    public List<ConversationThread> Threads { get; init; } = [];

    public List<FeedbackBatch> Batches { get; init; } = [];

    public List<AgentNotice> Notices { get; init; } = [];
}
