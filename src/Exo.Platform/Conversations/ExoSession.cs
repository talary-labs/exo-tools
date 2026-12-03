using System.Text.Json.Serialization;

namespace Exo.Platform.Conversations;

/// <summary>How a context is doing, most urgent first; each tool maps its own states onto these four.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ContextLevel>))]
public enum ContextLevel
{
    [JsonStringEnumMemberName("needs-you")]
    NeedsYou,

    [JsonStringEnumMemberName("waiting")]
    Waiting,

    [JsonStringEnumMemberName("in-progress")]
    InProgress,

    [JsonStringEnumMemberName("done")]
    Done,
}

/// <summary>One thing a session works on, such as a repo or a case.</summary>
/// <param name="Kind">What the tool calls a context, such as <c>repo</c>.</param>
/// <param name="Location">The local folder or address the agent acts in.</param>
/// <param name="Facts">More of the fixed header every message about the context starts with, such as the branch.</param>
public sealed record ExoContextInfo(string Id, string Kind, string Label, string Location, IReadOnlyList<KeyValuePair<string, string>> Facts)
{
    /// <summary>
    /// The line every message to the agent about this context starts with, for example
    /// <c>repo: cargo-api · path: C:\src\cargo-api · branch: main</c>, then the anchor when there is one.
    /// </summary>
    public string Header(string? anchor = null) =>
        string.Join(" · ", [$"{Kind}: {Label}", $"path: {Location}", .. Facts.Select(fact => $"{fact.Key}: {fact.Value}"), .. anchor is null ? [] : new[] { anchor }]);
}

/// <summary>What the developer last pointed at on the page, for the agent to read as context.</summary>
public sealed record Selection(string ContextId, string ItemType, string ItemRef, AnchorSnapshot Anchor, DateTime SelectedAt);

/// <summary>
/// A tool's session: its contexts, its conversation with the agent and what the developer points at. The conversation
/// is shared by every context; each thread and notice carries its own context.
/// </summary>
public sealed class ExoSession(string id, Conversation conversation, TimeProvider? time = null)
{
    private readonly Dictionary<string, ExoContextInfo> contexts = [];
    private readonly Lock gate = new();
    private readonly HashSet<string> agentContexts = [];
    private bool noticesLimited;
    private AgentPresence? presence;

    public string Id { get; } = id;

    public Conversation Conversation { get; } = conversation;

    public Selection? Selection { get; private set; }

    public bool Closed { get; private set; }

    /// <summary>True once the developer pressed Finish; the agent is told once, then closes the session.</summary>
    public bool Finished { get; private set; }

    internal bool FinishTold { get; set; }

    /// <summary>What the tool ends when the developer finishes, such as every open watch.</summary>
    public Func<CancellationToken, Task>? OnFinish { get; set; }

    /// <summary>True while the agent waits for feedback or its watcher checks for it, so the page can say so.</summary>
    public bool AgentWaiting => Volatile.Read(ref presence)?.Waiting ?? false;

    /// <summary>Counts the agent's waits and checks.</summary>
    public AgentPresence Presence =>
        LazyInitializer.EnsureInitialized(ref presence, () => new AgentPresence(time ?? TimeProvider.System, () => Conversation.Changed("agent-status")));

    public IReadOnlyList<ExoContextInfo> Contexts
    {
        get
        {
            lock (gate)
            {
                return [.. contexts.Values];
            }
        }
    }

    public ExoContextInfo? FindContext(string contextId)
    {
        lock (gate)
        {
            return contexts.GetValueOrDefault(contextId);
        }
    }

    public void AddContext(ExoContextInfo context)
    {
        lock (gate)
        {
            contexts[context.Id] = context;
        }

        Conversation.Changed("contexts");
    }

    /// <summary>
    /// Holds back notices about contexts the agent has not asked for with <see cref="AgentUses"/>, for a tool whose
    /// saved contexts outlive the agent that opened them.
    /// </summary>
    public void LimitNoticesToAgentContexts()
    {
        lock (gate)
        {
            noticesLimited = true;
        }
    }

    /// <summary>Records that the agent works on the context, so its notices reach the agent.</summary>
    public void AgentUses(string contextId)
    {
        lock (gate)
        {
            agentContexts.Add(contextId);
        }

        Conversation.Changed("contexts");
    }

    public bool NoticesReachAgent(string contextId)
    {
        lock (gate)
        {
            return !noticesLimited || agentContexts.Contains(contextId);
        }
    }

    /// <summary>True once this process's agent asked for the context with <see cref="AgentUses"/>.</summary>
    public bool AgentOpened(string contextId)
    {
        lock (gate)
        {
            return agentContexts.Contains(contextId);
        }
    }

    public void Select(Selection selection)
    {
        Selection = selection;
        Conversation.Changed("selection");
    }

    /// <summary>Ends the tool's open work and tells the agent the developer is done; a second call does nothing.</summary>
    public async Task FinishAsync(CancellationToken cancellationToken)
    {
        if (Finished || Closed)
        {
            return;
        }

        if (OnFinish is { } finish)
        {
            await finish(cancellationToken);
        }

        Finished = true;
        Conversation.Changed("finished");
    }

    public void Close()
    {
        Closed = true;
        Conversation.Changed("closed");
    }
}
