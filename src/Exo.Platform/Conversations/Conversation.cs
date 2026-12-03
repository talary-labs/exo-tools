namespace Exo.Platform.Conversations;

/// <summary>A request about the conversation that was refused, with a code the page and the agent can act on.</summary>
public sealed class ConversationException(string code, string message, bool notFound = false) : ExoException(message)
{
    public string Code { get; } = code;

    public bool NotFound { get; } = notFound;
}

/// <summary>
/// The threads between the developer and the agent, and the notices a tool sends the agent. Every change is saved and
/// announced, and wakes a waiting agent.
/// </summary>
/// <param name="save">Saves the state; called after every change, inside the lock.</param>
/// <param name="announce">Tells open pages what changed, such as <c>threads</c> or <c>notices</c>.</param>
public sealed class Conversation(ConversationState state, TimeProvider time, Action save, Action<string> announce)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private TaskCompletionSource signal = NewSignal();

    /// <summary>Completes on the next change, so a waiting agent can look again.</summary>
    public Task NextChange => Volatile.Read(ref signal).Task;

    public async Task<T> ReadAsync<T>(Func<ConversationState, T> read, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            return read(state);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Changes the state, then saves, announces <paramref name="what"/> and wakes a waiting agent.</summary>
    public async Task<T> ChangeAsync<T>(string what, Func<ConversationState, T> change, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        T result;
        try
        {
            result = change(state);
            save();
        }
        finally
        {
            gate.Release();
        }

        Changed(what);
        return result;
    }

    /// <summary>Like <see cref="ChangeAsync{T}"/>, but saves and announces only when <paramref name="change"/> returns a result.</summary>
    public async Task<T?> TryChangeAsync<T>(string what, Func<ConversationState, T?> change, CancellationToken cancellationToken)
        where T : class
    {
        await gate.WaitAsync(cancellationToken);
        T? result;
        try
        {
            result = change(state);
            if (result is not null)
            {
                save();
            }
        }
        finally
        {
            gate.Release();
        }

        if (result is not null)
        {
            Changed(what);
        }

        return result;
    }

    /// <summary>Announces a change made outside the conversation, such as a new context, and wakes a waiting agent.</summary>
    public void Changed(string what)
    {
        announce(what);
        Interlocked.Exchange(ref signal, NewSignal()).TrySetResult();
    }

    public Task<ConversationThread> StartThreadAsync(
        string contextId, string itemType, string itemRef, AnchorSnapshot anchor, string? body, string authorName, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var thread = new ConversationThread
            {
                Id = NewId("t"),
                ContextId = contextId,
                ItemType = itemType,
                ItemRef = itemRef,
                Anchor = anchor,
            };
            thread.Comments.Add(NewComment(AuthorKinds.Developer, authorName, RequireBody(body), CommentState.Draft));
            current.Threads.Add(thread);
            return thread;
        }, cancellationToken);

    public Task<ConversationComment> AddDraftReplyAsync(string threadId, string? body, string authorName, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var thread = FindThread(current, threadId);
            var comment = NewComment(AuthorKinds.Developer, authorName, RequireBody(body), CommentState.Draft);
            thread.Comments.Add(comment);
            thread.Resolved = false;
            thread.Dismissed = false;
            return comment;
        }, cancellationToken);

    public Task<ConversationComment> EditDraftAsync(string commentId, string? body, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var comment = FindDraft(current, commentId);
            comment.Body = RequireBody(body);
            comment.UpdatedAt = Now;
            return comment;
        }, cancellationToken);

    /// <summary>Deletes a draft; a thread left with no comments goes with it.</summary>
    public Task DeleteDraftAsync(string commentId, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            FindDraft(current, commentId);
            var thread = current.Threads.First(t => t.Comments.Any(c => c.Id == commentId));
            thread.Comments.RemoveAll(c => c.Id == commentId);
            if (thread.Comments.Count == 0)
            {
                current.Threads.Remove(thread);
            }

            return true;
        }, cancellationToken);

    public Task SetResolvedAsync(string threadId, bool resolved, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var thread = FindThread(current, threadId);
            thread.Resolved = resolved;
            if (!resolved)
            {
                thread.Dismissed = false;
            }

            return true;
        }, cancellationToken);

    public Task DismissAsync(string threadId, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            FindThread(current, threadId).Dismissed = true;
            return true;
        }, cancellationToken);

    /// <summary>Sends every draft to the agent as one batch; refused when there are none.</summary>
    public Task<FeedbackBatch> SendAsync(CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var drafts = current.Threads.SelectMany(t => t.Comments).Where(c => c.State == CommentState.Draft).ToList();
            if (drafts.Count == 0)
            {
                throw new ConversationException("no-drafts", "There are no drafts to send.");
            }

            var batch = new FeedbackBatch { Id = NewId("b"), CreatedAt = Now, CommentIds = [.. drafts.Select(c => c.Id)] };
            foreach (var draft in drafts)
            {
                draft.State = CommentState.Sent;
                draft.BatchId = batch.Id;
                draft.UpdatedAt = Now;
            }

            current.Batches.Add(batch);
            return batch;
        }, cancellationToken);

    /// <summary>The agent's reply in a thread; it reopens nothing unless asked, and resolves the thread when asked.</summary>
    public Task<ConversationComment> AgentReplyAsync(string threadId, string? body, bool resolve, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var thread = FindThread(current, threadId);
            var comment = NewComment(AuthorKinds.Agent, "Claude", RequireBody(body), CommentState.Sent);
            thread.Comments.Add(comment);
            thread.Dismissed = false;
            if (resolve)
            {
                thread.Resolved = true;
            }

            return comment;
        }, cancellationToken);

    /// <summary>Starts a thread from the agent, such as a question about a stage; the developer answers on the page or in the chat.</summary>
    public Task<ConversationThread> AgentStartThreadAsync(
        string contextId, string itemType, string itemRef, AnchorSnapshot anchor, string? body, CancellationToken cancellationToken) =>
        ChangeAsync("threads", current =>
        {
            var thread = new ConversationThread
            {
                Id = NewId("t"),
                ContextId = contextId,
                ItemType = itemType,
                ItemRef = itemRef,
                Anchor = anchor,
            };
            thread.Comments.Add(NewComment(AuthorKinds.Agent, "Claude", RequireBody(body), CommentState.Sent));
            current.Threads.Add(thread);
            return thread;
        }, cancellationToken);

    public Task<AgentNotice> NotifyAgentAsync(string contextId, string kind, string title, string body, CancellationToken cancellationToken) =>
        ChangeAsync("notices", current =>
        {
            var notice = new AgentNotice { Id = NewId("n"), ContextId = contextId, Kind = kind, Title = title, Body = body, CreatedAt = Now };
            current.Notices.Add(notice);
            return notice;
        }, cancellationToken);

    /// <summary>
    /// Adds a notice only when <paramref name="claim"/> returns true inside the same change, so a check such as "not told
    /// yet" and the notice it allows cannot be split by another caller or a cancellation.
    /// </summary>
    public Task<AgentNotice?> TryNotifyAgentAsync(
        Func<ConversationState, bool> claim, string contextId, string kind, string title, string body, CancellationToken cancellationToken) =>
        TryChangeAsync("notices", current =>
        {
            if (!claim(current))
            {
                return null;
            }

            var notice = new AgentNotice { Id = NewId("n"), ContextId = contextId, Kind = kind, Title = title, Body = body, CreatedAt = Now };
            current.Notices.Add(notice);
            return notice;
        }, cancellationToken);

    public static ConversationThread FindThread(ConversationState state, string threadId) =>
        state.Threads.FirstOrDefault(t => t.Id == threadId)
        ?? throw new ConversationException("thread-not-found", $"There is no thread {threadId}.", notFound: true);

    private static ConversationComment FindDraft(ConversationState state, string commentId)
    {
        var comment = state.Threads.SelectMany(t => t.Comments).FirstOrDefault(c => c.Id == commentId)
            ?? throw new ConversationException("comment-not-found", $"There is no comment {commentId}.", notFound: true);
        return comment.State == CommentState.Draft
            ? comment
            : throw new ConversationException("not-a-draft", "Only drafts can be changed; this comment was sent.");
    }

    private static string RequireBody(string? body) =>
        string.IsNullOrWhiteSpace(body) ? throw new ConversationException("empty-body", "The comment is empty.") : body.Trim();

    private ConversationComment NewComment(string authorKind, string authorName, string body, CommentState state) =>
        new() { Id = NewId("c"), AuthorKind = authorKind, AuthorName = authorName, Body = body, State = state, CreatedAt = Now, UpdatedAt = Now };

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private static string NewId(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..13];

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
