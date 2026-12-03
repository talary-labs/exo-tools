using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace ExoCode.Reviews;

/// <summary>How a process that serves a review can be reached, as written to its session file.</summary>
public sealed record SessionInfo(int Version, int Pid, int Port, string Token, string ReviewId, DateTime StartedAt)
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
            var written = DateTime.SpecifyKind(StartedAt, DateTimeKind.Utc);
            return process.StartTime.ToUniversalTime() > written.AddSeconds(1);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }
}

/// <summary>
/// The file in the git folder that tells <c>exocode watch</c> where a review is served. Only the current user can read
/// it on macOS and Linux; on Windows it has the git folder's permissions.
/// </summary>
public static class SessionFile
{
    private const string Suffix = ".server.json";

    public static string PathFor(string gitDir, string branch) =>
        Path.Combine(ReviewStateStore.FolderFor(gitDir), $"{ReviewStateStore.Slug(branch)}{Suffix}");

    /// <summary>Writes the file so a reader sees either the old content or the new, never half a file.</summary>
    public static void Write(string path, SessionInfo info)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var stream = new FileStream(temporaryPath, options))
        {
            JsonSerializer.Serialize(stream, info, JsonSerializerOptions.Web);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    /// <summary>The file's content, or null when it is missing or unreadable.</summary>
    public static SessionInfo? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<SessionInfo>(File.ReadAllText(path), JsonSerializerOptions.Web) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Deletes the file when it still belongs to <paramref name="reviewId"/> in this process.</summary>
    public static void Delete(string path, string reviewId)
    {
        try
        {
            if (Read(path) is { } info && (info.ReviewId != reviewId || info.Pid != Environment.ProcessId))
            {
                return;
            }

            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>The session file in <paramref name="gitDir"/> that names <paramref name="reviewId"/>, or null.</summary>
    public static string? FindByReview(string gitDir, string reviewId)
    {
        var folder = ReviewStateStore.FolderFor(gitDir);
        if (!Directory.Exists(folder))
        {
            return null;
        }

        return Directory.EnumerateFiles(folder, $"*{Suffix}").FirstOrDefault(path => Read(path)?.ReviewId == reviewId);
    }
}
