using System.Text.Json.Serialization;

namespace Exo.Platform.Conversations;

public sealed record AuthorView(string Kind, string Name);

/// <param name="Delivered">For a sent comment from the developer: whether the agent took it.</param>
public sealed record CommentView(
    string Id,
    AuthorView Author,
    string Body,
    string State,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Delivered);

public sealed record ThreadView(
    string Id,
    string ContextId,
    string ItemType,
    string ItemRef,
    AnchorSnapshot Anchor,
    bool Resolved,
    bool Dismissed,
    IReadOnlyList<CommentView> Comments);

/// <summary>The threads as the page reads them, with each sent comment's delivery.</summary>
public static class ConversationViews
{
    public static IReadOnlyList<ThreadView> Threads(ConversationState state)
    {
        var delivered = state.Batches.Where(b => b.DeliveredAt is not null).Select(b => b.Id).ToHashSet();
        return
        [
            .. state.Threads.Select(thread => new ThreadView(
                thread.Id,
                thread.ContextId,
                thread.ItemType,
                thread.ItemRef,
                thread.Anchor,
                thread.Resolved,
                thread.Dismissed,
                [
                    .. thread.Comments.Select(c => new CommentView(
                        c.Id,
                        new AuthorView(c.AuthorKind, c.AuthorName),
                        c.Body,
                        c.State == CommentState.Draft ? "draft" : "sent",
                        c.CreatedAt,
                        c.UpdatedAt,
                        c.State == CommentState.Sent && c.AuthorKind == AuthorKinds.Developer && c.BatchId is not null
                            ? delivered.Contains(c.BatchId)
                            : null)),
                ])),
        ];
    }
}
