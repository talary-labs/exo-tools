using Microsoft.Extensions.Logging;

namespace ExoCode.Reviews;

/// <summary>
/// Calls back once a burst of file changes in a working tree has settled. Changes inside <c>.git</c> count only for
/// <c>HEAD</c>, <c>index</c> and <c>refs</c>. Watcher failures are logged, never thrown.
/// </summary>
public sealed class WorkingTreeWatcher : IDisposable
{
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(400);

    private readonly string root;
    private readonly Func<Task> changed;
    private readonly ILogger logger;
    private readonly TimeSpan debounce;
    private readonly ITimer timer;
    private readonly FileSystemWatcher? watcher;
    private int disposed;

    public WorkingTreeWatcher(string root, Func<Task> changed, ILogger logger, TimeSpan? debounce = null, TimeProvider? time = null)
    {
        this.root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        this.changed = changed;
        this.logger = logger;
        this.debounce = debounce ?? DefaultDebounce;
        timer = (time ?? TimeProvider.System).CreateTimer(_ => Fire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        try
        {
            watcher = new FileSystemWatcher(this.root)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 64 * 1024,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Changed += OnEvent;
            watcher.Created += OnEvent;
            watcher.Deleted += OnEvent;
            watcher.Renamed += OnEvent;
            watcher.Error += OnError;
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            logger.LogWarning(exception, "Could not watch {Root} for changes; relying on the periodic rebuild", this.root);
            watcher?.Dispose();
            watcher = null;
        }
    }

    /// <summary>True while file events arrive; false when the watcher could not start.</summary>
    public bool Watching => watcher is not null;

    /// <summary>Whether a change at <paramref name="relativePath"/> (forward or back slashes) can change the review.</summary>
    public static bool Matters(string relativePath)
    {
        var path = relativePath.Replace('\\', '/');
        if (!path.Equals(".git", StringComparison.OrdinalIgnoreCase) && !path.StartsWith(".git/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var inside = path.Length > 5 ? path[5..] : "";
        return inside is "HEAD" or "index" || inside.StartsWith("refs/", StringComparison.Ordinal) || inside == "refs";
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        if (watcher is not null)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        timer.Dispose();
    }

    private void OnEvent(object sender, FileSystemEventArgs change)
    {
        var relative = Path.GetRelativePath(root, change.FullPath);
        var oldRelative = change is RenamedEventArgs renamed ? Path.GetRelativePath(root, renamed.OldFullPath) : null;
        if (Matters(relative) || (oldRelative is not null && Matters(oldRelative)))
        {
            Schedule();
        }
    }

    // A lost event, for example a buffer overflow, may hide a change, so rebuild anyway.
    private void OnError(object sender, ErrorEventArgs error)
    {
        logger.LogWarning(error.GetException(), "Watching {Root} for changes failed; rebuilding the review", root);
        Schedule();
    }

    private void Schedule()
    {
        if (Volatile.Read(ref disposed) == 0)
        {
            try
            {
                timer.Change(debounce, Timeout.InfiniteTimeSpan);
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    private void Fire()
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await changed();
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not rebuild the review after changes in {Root}", root);
            }
        });
    }
}
