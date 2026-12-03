using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Exo.Platform.Conversations;

/// <param name="Note">Why the thread stayed open although the agent asked to resolve it.</param>
public sealed record ReplyResult(
    string ThreadId,
    string CommentId,
    bool Resolved,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Note = null);

public sealed record SelectionResult(
    string Status,
    string? Header = null,
    string? ItemType = null,
    string? ItemRef = null,
    AnchorSnapshot? Anchor = null,
    DateTime? SelectedAt = null);

public sealed record CloseResult(bool Closed);

/// <summary>
/// The MCP tools every Exo tool has: the loop between the developer and the agent. A tool adds them with
/// <c>WithTools&lt;CoreTools&gt;()</c> beside its own domain tools.
/// </summary>
[McpServerToolType]
public sealed class CoreTools(IExoSessions sessions, AgentFeedback feedback)
{
    [McpServerTool(Name = "wait_for_feedback")]
    [Description("Blocks until the developer sends comments or the tool has news for you, then returns them grouped by context, each with the context header (name and local path) to act in. Returns 'pending' when the time runs out; call it again. Returns 'finished' (or feedback with finished: true) when the developer pressed Finish: answer any comments, stop the watcher, call close_session and sum up in the chat.")]
    public async Task<FeedbackResult> WaitForFeedbackAsync(
        IProgress<ProgressNotificationValue> progress,
        [Description("Seconds to wait, 10 to 3600. Default 600.")] int? timeoutSec = null,
        CancellationToken cancellationToken = default)
    {
        var session = Require(null);
        var seconds = Math.Clamp(timeoutSec ?? 600, 10, 3600);
        var reporter = new Progress<WaitProgress>(p =>
            progress.Report(new ProgressNotificationValue { Progress = p.WaitedSec, Total = p.TimeoutSec, Message = p.Message }));
        return await feedback.WaitAsync(session, TimeSpan.FromSeconds(seconds), reporter, cancellationToken);
    }

    [McpServerTool(Name = "reply_in_thread")]
    [Description("Replies in a thread, by its id. Set resolved only when the thread's ask is done and the reply asks nothing; a reply with a question keeps the thread open. Pass contextId to have the tool refuse a reply that would land in another context.")]
    public async Task<ReplyResult> ReplyInThreadAsync(
        [Description("The thread's id, from wait_for_feedback.")] string threadId,
        [Description("Markdown.")] string body,
        [Description("True to resolve the thread with this reply.")] bool? resolved = null,
        [Description("The context you are acting in; the reply is refused if the thread belongs to another.")] string? contextId = null,
        CancellationToken cancellationToken = default)
    {
        var session = Require(null);
        await EnsureContextAsync(session, threadId, contextId, cancellationToken);
        var keptOpen = resolved == true && ReplyText.AsksAQuestion(body);
        var comment = await Run(() => session.Conversation.AgentReplyAsync(threadId, body, resolved == true && !keptOpen, cancellationToken));
        return new ReplyResult(threadId, comment.Id, resolved == true && !keptOpen, keptOpen ? ReplyText.KeptOpen : null);
    }

    [McpServerTool(Name = "set_item_status")]
    [Description("Resolves or reopens a thread. Statuses that only the developer may set, such as confirming a follow-up or a finding, are not available to you.")]
    public async Task<ReplyResult> SetItemStatusAsync(
        [Description("The thread's id.")] string threadId,
        [Description("'resolved' or 'open'.")] string status,
        CancellationToken cancellationToken = default)
    {
        var session = Require(null);
        var resolved = status switch
        {
            "resolved" => true,
            "open" => false,
            _ => throw new McpException("The status must be 'resolved' or 'open'."),
        };
        await Run(async () =>
        {
            await session.Conversation.SetResolvedAsync(threadId, resolved, cancellationToken);
            return true;
        });
        return new ReplyResult(threadId, "", resolved);
    }

    [McpServerTool(Name = "get_selection")]
    [Description("What the developer last pointed at on the page, with the context header to act in. Read it when the developer says 'this' or 'here'.")]
    public SelectionResult GetSelection()
    {
        var session = Require(null);
        if (session.Selection is not { } selection)
        {
            return new SelectionResult("none");
        }

        var anchor = $"{selection.ItemType}: {selection.Anchor.Title}";
        return new SelectionResult(
            "selected",
            session.FindContext(selection.ContextId)?.Header(anchor) ?? anchor,
            selection.ItemType,
            selection.ItemRef,
            selection.Anchor,
            selection.SelectedAt);
    }

    [McpServerTool(Name = "close_session")]
    [Description("Closes the session: the page takes no more comments. Call it only when the developer is done or asks you to.")]
    public CloseResult CloseSession()
    {
        Require(null).Close();
        return new CloseResult(true);
    }

    private ExoSession Require(string? sessionId) =>
        sessions.Find(sessionId) ?? throw new McpException("No session is open. Open the tool first.");

    private static async Task EnsureContextAsync(ExoSession session, string threadId, string? contextId, CancellationToken cancellationToken = default)
    {
        if (contextId is null)
        {
            return;
        }

        var actual = await Run(() => session.Conversation.ReadAsync(state => Conversation.FindThread(state, threadId).ContextId, cancellationToken));
        if (actual != contextId)
        {
            var label = session.FindContext(actual)?.Header() ?? actual;
            throw new McpException($"Thread {threadId} belongs to another context ({label}), not {contextId}. Nothing was changed.");
        }
    }

    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (ConversationException exception)
        {
            throw new McpException(exception.Message);
        }
    }
}
