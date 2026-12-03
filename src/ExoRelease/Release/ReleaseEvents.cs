using System.Text.Json;

namespace ExoRelease.Release;

/// <summary>Tells open pages that something changed; the page reads again what the reason names.</summary>
/// <param name="Reason">Such as <c>threads</c>, <c>pipelines</c>, <c>watches</c> or <c>agent-status</c>.</param>
public sealed record ReleaseEvent(string SessionId, string EventName, string Reason, bool? AgentWaiting = null) : PageEvent(SessionId)
{
    public override string Name => EventName;

    public override string Data() => JsonSerializer.Serialize(new { SessionId, Reason, AgentWaiting }, JsonSerializerOptions.Web);

    public static ReleaseEvent For(string sessionId, string reason, bool agentWaiting) => reason switch
    {
        "threads" => new(sessionId, "threads-updated", reason),
        "agent-status" => new(sessionId, "agent-status", reason, agentWaiting),
        "closed" => new(sessionId, "session-closed", reason),
        _ => new(sessionId, "session-updated", reason),
    };
}

public sealed class ReleaseEvents : EventHub<ReleaseEvent>;
