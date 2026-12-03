using System.Text.Json.Serialization;

namespace Exo.Platform.Conversations;

/// <summary>An earlier message of the thread, so the agent reads a reply in its place.</summary>
public sealed record EarlierMessage(string Author, string Body);

/// <param name="Header">The context header and the anchor, which every message to the agent starts with.</param>
public sealed record FeedbackComment(string ThreadId, string CommentId, string Header, string Body, IReadOnlyList<EarlierMessage> Earlier);

public sealed record FeedbackNotice(string Id, string Kind, string Title, string Body);

/// <summary>Everything for one context, so the agent acts in the right folder.</summary>
public sealed record FeedbackGroup(string ContextId, string Header, IReadOnlyList<FeedbackComment> Comments, IReadOnlyList<FeedbackNotice> Notices);

/// <summary>
/// What a wait returned: <c>feedback</c> with comments and notices grouped by context, <c>pending</c> when the time ran
/// out, or <c>closed</c>.
/// </summary>
public sealed record FeedbackResult(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Summary = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FeedbackGroup>? Groups = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? WaitedSec = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? OpenDrafts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Finished = null);

/// <summary>What waits for the agent, without taking it: <c>feedback</c> with a count, <c>finished</c>, <c>none</c>, or <c>closed</c>.</summary>
public sealed record PendingFeedback(string Status, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Count = null);

/// <summary>How long a wait has lasted, reported while it goes on.</summary>
public sealed record WaitProgress(int WaitedSec, int TimeoutSec, string Message);

/// <summary>Hands sent batches and notices to the agent, oldest first and each exactly once.</summary>
public sealed class AgentFeedback(TimeProvider time)
{
    public const string FinishedText =
        "The developer finished the session, and the tool ended its open work. Stop the watcher, call close_session, and sum up in the chat what each item reached.";

    public static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Returns everything the agent has not received, waiting up to <paramref name="timeout"/> for something. Items
    /// count as received only when returned, so a cancelled wait leaves them for the next one.
    /// </summary>
    public async Task<FeedbackResult> WaitAsync(ExoSession session, TimeSpan timeout, IProgress<WaitProgress>? progress, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        using var visit = session.Presence.Enter();
        while (true)
        {
            if (session.Closed)
            {
                return new FeedbackResult("closed");
            }

            var change = session.Conversation.NextChange;
            var taken = await session.Conversation.TryChangeAsync("threads", state => Take(session, state), cancellationToken);
            if (taken is not null)
            {
                visit.TookWork();
                return taken;
            }

            var elapsed = time.GetElapsedTime(started);
            if (elapsed >= timeout)
            {
                var drafts = await session.Conversation.ReadAsync(DraftCount, cancellationToken);
                return new FeedbackResult("pending", WaitedSec: (int)timeout.TotalSeconds, OpenDrafts: drafts);
            }

            var untilTick = ProgressInterval - TimeSpan.FromTicks(elapsed.Ticks % ProgressInterval.Ticks);
            using var delayEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var delay = Task.Delay(untilTick < timeout - elapsed ? untilTick : timeout - elapsed, time, delayEnded.Token);
            var first = await Task.WhenAny(change, delay);
            await delayEnded.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (first == delay)
            {
                elapsed = time.GetElapsedTime(started);
                progress?.Report(new WaitProgress((int)elapsed.TotalSeconds, (int)timeout.TotalSeconds, "Waiting for the developer or a change"));
            }
        }
    }

    /// <summary>Says whether anything waits for the agent, waiting up to <paramref name="timeout"/>, without handing it over.</summary>
    public async Task<PendingFeedback> PeekAsync(ExoSession session, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        using var visit = session.Presence.Enter();
        while (true)
        {
            if (session.Closed)
            {
                return new PendingFeedback("closed");
            }

            var change = session.Conversation.NextChange;
            var count = await session.Conversation.ReadAsync(
                state => state.Batches.Where(b => b.DeliveredAt is null).Sum(b => b.CommentIds.Count) + state.Notices.Count(n => n.DeliveredAt is null && session.NoticesReachAgent(n.ContextId)),
                cancellationToken);
            if (count > 0)
            {
                return new PendingFeedback("feedback", count);
            }

            if (session.Finished && !session.FinishTold)
            {
                return new PendingFeedback("finished");
            }

            var remaining = timeout - time.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
            {
                return new PendingFeedback("none");
            }

            using var delayEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await Task.WhenAny(change, Task.Delay(remaining, time, delayEnded.Token));
            await delayEnded.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private FeedbackResult? Take(ExoSession session, ConversationState state)
    {
        var batches = state.Batches.Where(b => b.DeliveredAt is null).ToList();
        var notices = state.Notices.Where(n => n.DeliveredAt is null && session.NoticesReachAgent(n.ContextId)).ToList();
        if (batches.Count == 0 && notices.Count == 0)
        {
            if (!session.Finished || session.FinishTold)
            {
                return null;
            }

            session.FinishTold = true;
            return new FeedbackResult("finished", FinishedText);
        }

        var now = time.GetUtcNow().UtcDateTime;
        batches.ForEach(b => b.DeliveredAt = now);
        notices.ForEach(n => n.DeliveredAt = now);

        var commentIds = batches.SelectMany(b => b.CommentIds).ToHashSet();
        var comments = state.Threads
            .SelectMany(thread => thread.Comments.Where(c => commentIds.Contains(c.Id)).Select(comment => (thread, comment)))
            .ToList();
        var contextIds = comments.Select(item => item.thread.ContextId).Concat(notices.Select(n => n.ContextId)).Distinct().ToList();

        var groups = contextIds.Select(contextId =>
        {
            var context = session.FindContext(contextId);
            var header = context?.Header() ?? $"context: {contextId}";
            return new FeedbackGroup(
                contextId,
                header,
                [
                    .. comments.Where(item => item.thread.ContextId == contextId).Select(item => new FeedbackComment(
                        item.thread.Id,
                        item.comment.Id,
                        context?.Header(AnchorText(item.thread)) ?? AnchorText(item.thread),
                        item.comment.Body,
                        [
                            .. item.thread.Comments
                                .TakeWhile(c => c.Id != item.comment.Id)
                                .Select(c => new EarlierMessage(c.AuthorKind == AuthorKinds.Agent ? "agent" : "developer", c.Body)),
                        ])),
                ],
                [.. notices.Where(n => n.ContextId == contextId).Select(n => new FeedbackNotice(n.Id, n.Kind, n.Title, n.Body))]);
        }).ToList();

        var finished = session.Finished && !session.FinishTold;
        session.FinishTold |= finished;
        return new FeedbackResult("feedback", Summarise(groups, session), groups, Finished: finished ? true : null);
    }

    private static string AnchorText(ConversationThread thread) =>
        $"{thread.ItemType}: {thread.Anchor.Title}{(thread.Anchor.Subtitle is { } subtitle ? $" ({subtitle})" : "")}";

    /// <summary>For example "2 comments on cargo-api, 1 notice on cargo-infra".</summary>
    private static string Summarise(IEnumerable<FeedbackGroup> groups, ExoSession session) =>
        string.Join(", ", groups.Select(group =>
        {
            var label = session.FindContext(group.ContextId)?.Label ?? group.ContextId;
            var parts = new List<string>();
            if (group.Comments.Count > 0)
            {
                parts.Add($"{group.Comments.Count} {(group.Comments.Count == 1 ? "comment" : "comments")}");
            }

            if (group.Notices.Count > 0)
            {
                parts.Add($"{group.Notices.Count} {(group.Notices.Count == 1 ? "notice" : "notices")}");
            }

            return $"{string.Join(" and ", parts)} on {label}";
        }));

    private static int DraftCount(ConversationState state) =>
        state.Threads.Sum(thread => thread.Comments.Count(c => c.State == CommentState.Draft));
}
