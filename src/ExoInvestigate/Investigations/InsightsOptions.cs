using System.Text.Json;

namespace ExoInvestigate.Investigations;

/// <summary>Where ExoInvestigate keeps its state, and the stores it queries when the agent names none.</summary>
public sealed class InsightsOptions
{
    public const string StateDirVariable = "EXO_STATE_DIR";

    /// <summary>The tool's folder: saved queries and investigation files, and a state folder per Claude session.</summary>
    public string ToolFolder { get; init; } = DefaultToolFolder();

    public string? SessionId { get; init; } = SessionFolders.CurrentSessionId();

    public string StateDir => SessionFolders.For(ToolFolder, SessionId);

    /// <summary>How long a session folder no process holds is kept after its last change.</summary>
    public TimeSpan SessionLifetime { get; init; } = TimeSpan.FromDays(30);

    /// <summary>The shared Log Analytics workspace of each environment, the investigation skill's default route.</summary>
    public IReadOnlyDictionary<string, string> Workspaces { get; init; } = new Dictionary<string, string>
    {
        ["prd"] = "88888888-8367-423c-90c6-648bf5711aef",
        ["stg"] = "77777777-7777-4777-8777-777777777777",
    };

    /// <summary>How many rows go to the agent in full; a larger result goes as a summary and a sample.</summary>
    public int InlineRows { get; init; } = 50;

    /// <summary>The most rows the agent may ask to get in full.</summary>
    public int MaxInlineRows { get; init; } = 5000;

    /// <summary>How long the stores keep logs; a range older than this reads nothing.</summary>
    public TimeSpan Retention { get; init; } = TimeSpan.FromDays(90);

    public static string DefaultToolFolder() =>
        StateDirIn(Environment.GetEnvironmentVariable(StateDirVariable) is { Length: > 0 } dir
            ? dir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Exo"));

    /// <summary>The tool's folder in <paramref name="parent"/>, moved from the name it had before (ExoInsights) on first use.</summary>
    public static string StateDirIn(string parent)
    {
        var folder = Path.Combine(parent, "exoinvestigate");
        var legacy = Path.Combine(parent, "exoinsights");
        if (!Directory.Exists(folder) && Directory.Exists(legacy))
        {
            try
            {
                Directory.Move(legacy, folder);
            }
            catch (IOException)
            {
                // Another process moved it first, or a file in it is open; either way the new folder is used from here on.
            }
        }

        return folder;
    }
}

/// <summary>A request ExoInvestigate refused, with a message for the engineer or the agent.</summary>
public sealed class InsightsException(string code, string message, bool notFound = false) : ExoException(message)
{
    public string Code { get; } = code;

    public bool NotFound { get; } = notFound;
}

/// <summary>Tells open pages that something changed; the page reads again what the reason names.</summary>
public sealed record InsightsEvent(string SessionId, string EventName, string Reason, bool? AgentWaiting = null) : PageEvent(SessionId)
{
    public override string Name => EventName;

    public override string Data() => JsonSerializer.Serialize(new { SessionId, Reason, AgentWaiting }, JsonSerializerOptions.Web);

    public static InsightsEvent For(string sessionId, string reason, bool agentWaiting) => reason switch
    {
        "threads" => new(sessionId, "threads-updated", reason),
        "agent-status" => new(sessionId, "agent-status", reason, agentWaiting),
        "closed" => new(sessionId, "session-closed", reason),
        _ => new(sessionId, "session-updated", reason),
    };
}

public sealed class InsightsEvents : EventHub<InsightsEvent>;
