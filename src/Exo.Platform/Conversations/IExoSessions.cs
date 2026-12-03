namespace Exo.Platform.Conversations;

/// <summary>The sessions a tool's process holds; most tools hold one.</summary>
public interface IExoSessions
{
    /// <summary>The session with <paramref name="sessionId"/>, or the process's session when null; null when there is none.</summary>
    ExoSession? Find(string? sessionId);
}
