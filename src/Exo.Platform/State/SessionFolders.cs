namespace Exo.Platform.State;

/// <summary>An earlier session's state folder, and whether a running process still holds it.</summary>
public sealed record EarlierSession(string Id, string Folder, DateTime LastChanged, bool Running);

/// <summary>
/// Gives each Claude session its own state folder inside a tool's folder, so sessions never share work. Without a
/// session id the tool's folder itself is used, which is also where state from before session folders lives.
/// </summary>
public static class SessionFolders
{
    public const string SessionIdVariable = "CLAUDE_CODE_SESSION_ID";

    /// <summary>The name the tool's own folder has in a list of earlier sessions.</summary>
    public const string SharedId = "shared";

    private const string StateFile = "state.json";
    private const string ClaimFile = "claim.json";

    /// <summary>The Claude session this process runs in, or null when Claude Code did not say or the id is not safe as a folder name.</summary>
    public static string? CurrentSessionId() =>
        Environment.GetEnvironmentVariable(SessionIdVariable) is { Length: > 0 and <= 64 } id && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            ? id
            : null;

    public static string For(string toolFolder, string? sessionId) =>
        sessionId is null ? toolFolder : Path.Combine(toolFolder, "sessions", sessionId);

    /// <summary>Every other session folder with saved state, newest first; the shared folder counts as one.</summary>
    public static IReadOnlyList<EarlierSession> Earlier(string toolFolder, string currentFolder)
    {
        var folders = new List<(string Id, string Folder)> { (SharedId, toolFolder) };
        var sessions = Path.Combine(toolFolder, "sessions");
        if (Directory.Exists(sessions))
        {
            folders.AddRange(Directory.EnumerateDirectories(sessions).Select(folder => (Path.GetFileName(folder), folder)));
        }

        return
        [
            .. folders
                .Where(f => !SameFolder(f.Folder, currentFolder) && File.Exists(Path.Combine(f.Folder, StateFile)))
                .Select(f => new EarlierSession(
                    f.Id,
                    f.Folder,
                    File.GetLastWriteTimeUtc(Path.Combine(f.Folder, StateFile)),
                    ToolClaim.Read(Path.Combine(f.Folder, ClaimFile)) is { } claim && claim.Pid != Environment.ProcessId && claim.ProcessRunning()))
                .OrderByDescending(s => s.LastChanged),
        ];
    }

    /// <summary>The folder of the earlier session <paramref name="id"/>, or null when there is none.</summary>
    public static EarlierSession? FindEarlier(string toolFolder, string currentFolder, string id) =>
        Earlier(toolFolder, currentFolder).FirstOrDefault(s => s.Id == id);

    /// <summary>Deletes session folders unchanged for <paramref name="age"/> that no running process holds.</summary>
    public static void Prune(string toolFolder, string currentFolder, TimeSpan age, DateTime now)
    {
        foreach (var session in Earlier(toolFolder, currentFolder).Where(s => s.Id != SharedId && !s.Running && now - s.LastChanged > age))
        {
            try
            {
                Directory.Delete(session.Folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A file in use keeps the folder until a later prune.
            }
        }
    }

    private static bool SameFolder(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
}
