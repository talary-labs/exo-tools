using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace Exo.Platform.State;

/// <summary>How the process that holds a piece of work can be reached, as written to its claim file.</summary>
public sealed record ClaimInfo(int Version, int Pid, int Port, string Token, string SessionId, DateTime StartedAt)
{
    public const int CurrentVersion = 1;

    /// <summary>Whether the process that wrote the file is still running; it says nothing about the server answering.</summary>
    public bool ProcessRunning()
    {
        try
        {
            using var process = Process.GetProcessById(Pid);
            return !process.HasExited && !StartedAfterTheFile(process);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>A process that started after the file was written only reuses the pid of the one that wrote it.</summary>
    private bool StartedAfterTheFile(Process process)
    {
        try
        {
            return process.StartTime.ToUniversalTime() > DateTime.SpecifyKind(StartedAt, DateTimeKind.Utc).AddSeconds(1);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }
}

/// <summary>
/// A file that says which process holds a piece of work, such as a repo's watches, so a second session does not
/// change it at the same time and a watcher command can find the server.
/// </summary>
public static class ToolClaim
{
    /// <summary>The claim of another running process, or null when this process may take the work.</summary>
    public static ClaimInfo? OtherHolder(string path) =>
        Read(path) is { } claim && claim.Pid != Environment.ProcessId && claim.ProcessRunning() ? claim : null;

    public static void Write(string path, ClaimInfo claim) => AtomicFile.Write(path, JsonSerializer.Serialize(claim, JsonSerializerOptions.Web));

    /// <summary>The claim, or null when the file is missing or unreadable.</summary>
    public static ClaimInfo? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<ClaimInfo>(File.ReadAllText(path), JsonSerializerOptions.Web) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Deletes the claim when this process still holds it.</summary>
    public static void Release(string path)
    {
        try
        {
            if (Read(path) is { } claim && claim.Pid == Environment.ProcessId)
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
