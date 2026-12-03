using Microsoft.Extensions.Logging;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <param name="Changed">True when any thread moved or became outdated.</param>
/// <param name="NewlyOutdated">The threads that became outdated.</param>
public sealed record ReanchorResult(bool Changed, IReadOnlyList<string> NewlyOutdated);

/// <summary>The git reads shared by the threads of one pass, so each commit pair and blob is read once.</summary>
public sealed class ChangesCache
{
    /// <summary>The files changed between two commits, by their path in the first commit; added files left out.</summary>
    internal Dictionary<(string From, string To), Dictionary<string, ChangedFile>> Changes { get; } = [];

    internal Dictionary<(string OldBlob, string NewBlob), IReadOnlyList<DiffHunk>> Hunks { get; } = [];

    internal Dictionary<string, BlobLines> Lines { get; } = [];
}

/// <summary>Keeps live threads on the code they were written on when the branch or its merge base moves.</summary>
public sealed class ThreadReanchorer(GitReader git, TimeProvider time, ILogger<ThreadReanchorer> logger)
{
    /// <summary>Moves or outdates every live thread for <paramref name="next"/>; call under the review's lock.</summary>
    public async Task<ReanchorResult> ReanchorAsync(OpenReview review, ReviewSnapshot next, CancellationToken cancellationToken)
    {
        var root = next.RepoRoot;
        var cache = new ChangesCache();
        var changed = false;
        List<string> outdated = [];

        foreach (var thread in review.State.Threads)
        {
            if (thread.Outdated || thread.Position is not { } position)
            {
                continue;
            }

            // Working tree content has no commit, so such threads follow their blob instead.
            var followBlob = thread.Side == ReviewSide.Head && (next.Mode == ReviewMode.WorkingTree || position.WorkingTree);
            var newCommit = thread.Side == ReviewSide.Head ? next.Head : next.MergeBase;
            if (!followBlob && position.Commit == newCommit)
            {
                continue;
            }

            ThreadPosition? moved;
            try
            {
                moved = followBlob
                    ? await FollowBlobAsync(root, thread.File ?? position.File, position, thread.Anchor.Code, next, cache, cancellationToken)
                    : await FollowAsync(root, position, thread.Anchor.Code, newCommit, cache, cancellationToken);
            }
            catch (GitCommandException exception)
            {
                logger.LogWarning(exception, "Could not follow thread {ThreadId}; marking it outdated", thread.Id);
                moved = null;
            }

            if (followBlob && moved is not null && SamePlace(moved, position))
            {
                continue;
            }

            changed = true;

            if (moved is null)
            {
                thread.Outdated = true;
                thread.OutdatedAt = time.GetUtcNow().UtcDateTime;
                thread.Position = null;
                outdated.Add(thread.Id);
                continue;
            }

            thread.Position = moved;
            thread.File = thread.Side == ReviewSide.Head ? moved.File : ReviewPathOfBaseFile(next, moved.File);
        }

        return new ReanchorResult(changed, outdated);
    }

    /// <summary>
    /// Where the lines at <paramref name="position"/>, holding <paramref name="code"/>, are in
    /// <paramref name="newCommit"/>; null when they changed or their file is gone.
    /// </summary>
    public async Task<ThreadPosition?> FollowAsync(
        string root,
        ThreadPosition position,
        string code,
        string newCommit,
        ChangesCache cache,
        CancellationToken cancellationToken)
    {
        if (position.Commit == newCommit)
        {
            return position;
        }

        if (!cache.Changes.TryGetValue((position.Commit, newCommit), out var changes))
        {
            changes = [];
            foreach (var change in await git.RawChangesAsync(root, position.Commit, newCommit, cancellationToken))
            {
                if (change.Status != ChangeStatus.Added)
                {
                    changes[change.OldPath ?? change.Path] = change;
                }
            }

            cache.Changes[(position.Commit, newCommit)] = changes;
        }

        if (!changes.TryGetValue(position.File, out var entry))
        {
            return Moved(position.File, position.StartLine, position.EndLine);
        }

        if (entry.Status == ChangeStatus.Deleted || entry.BaseBlob is null || entry.HeadBlob is null)
        {
            return null;
        }

        if (entry.BaseBlob == entry.HeadBlob)
        {
            return Moved(entry.Path, position.StartLine, position.EndLine);
        }

        if (!cache.Hunks.TryGetValue((entry.BaseBlob, entry.HeadBlob), out var hunks))
        {
            hunks = LineRangeMapper.ParseHunks(await git.DiffBlobsAsync(root, entry.BaseBlob, entry.HeadBlob, cancellationToken));
            cache.Hunks[(entry.BaseBlob, entry.HeadBlob)] = hunks;
        }

        if (LineRangeMapper.Map(hunks, position.StartLine, position.EndLine) is not { } range)
        {
            return null;
        }

        // A wrong mapping must outdate the thread rather than show it on other code.
        if (!cache.Lines.TryGetValue(entry.HeadBlob, out var lines))
        {
            lines = await BlobLines.ReadAsync(git, root, entry.HeadBlob, cancellationToken);
            cache.Lines[entry.HeadBlob] = lines;
        }

        if (range.EndLine > lines.Count || lines.Slice(range.StartLine, range.EndLine) != code)
        {
            return null;
        }

        return Moved(entry.Path, range.StartLine, range.EndLine);

        ThreadPosition Moved(string file, int startLine, int endLine) =>
            new() { Commit = newCommit, File = file, StartLine = startLine, EndLine = endLine };
    }

    /// <summary>
    /// Where the branch-side lines at <paramref name="position"/>, holding <paramref name="code"/>, are in the content
    /// <paramref name="next"/> shows for <paramref name="path"/>; null when they changed or the file is gone.
    /// </summary>
    private async Task<ThreadPosition?> FollowBlobAsync(
        string root,
        string path,
        ThreadPosition position,
        string code,
        ReviewSnapshot next,
        ChangesCache cache,
        CancellationToken cancellationToken)
    {
        string? newBlob;
        var uncommitted = false;
        var listed = next.FindFile(path)
            ?? next.Files.FirstOrDefault(file => file.Status == ChangeStatus.Renamed && file.OldPath == path);
        if (listed is { } file)
        {
            path = file.Path;
            newBlob = file.HeadBlob;
            uncommitted = file.Uncommitted;
            if (newBlob is null)
            {
                return null;
            }
        }
        else
        {
            // A file the review does not list has the same content as at the merge base.
            newBlob = await git.BlobAtAsync(root, next.Mode == ReviewMode.WorkingTree ? next.MergeBase : next.Head, path, cancellationToken);
        }

        if (newBlob is null)
        {
            // The file may have been renamed in a commit, which only the commit comparison can follow.
            return position.Commit != next.Head && !position.WorkingTree
                ? await FollowAsync(root, position, code, next.Head, cache, cancellationToken)
                : null;
        }

        var oldBlob = position.Blob ?? await git.BlobAtAsync(root, position.Commit, position.File, cancellationToken);
        if (oldBlob is null)
        {
            return null;
        }

        if (await MapAsync(root, oldBlob, newBlob, position.StartLine, position.EndLine, code, cache, cancellationToken) is not { } range)
        {
            return null;
        }

        return new ThreadPosition
        {
            Commit = next.Head,
            File = path,
            StartLine = range.StartLine,
            EndLine = range.EndLine,
            Blob = newBlob,
            WorkingTree = uncommitted,
        };
    }

    /// <summary>
    /// Where lines <paramref name="startLine"/> to <paramref name="endLine"/> of <paramref name="oldBlob"/>, holding
    /// <paramref name="code"/>, are in <paramref name="newBlob"/>; null when they changed.
    /// </summary>
    internal async Task<MappedRange?> MapAsync(
        string root,
        string oldBlob,
        string newBlob,
        int startLine,
        int endLine,
        string code,
        ChangesCache cache,
        CancellationToken cancellationToken)
    {
        if (oldBlob == newBlob)
        {
            return new MappedRange(startLine, endLine);
        }

        if (!cache.Hunks.TryGetValue((oldBlob, newBlob), out var hunks))
        {
            hunks = LineRangeMapper.ParseHunks(await git.DiffBlobsAsync(root, oldBlob, newBlob, cancellationToken));
            cache.Hunks[(oldBlob, newBlob)] = hunks;
        }

        if (LineRangeMapper.Map(hunks, startLine, endLine) is not { } mapped)
        {
            return null;
        }

        if (!cache.Lines.TryGetValue(newBlob, out var lines))
        {
            lines = await BlobLines.ReadAsync(git, root, newBlob, cancellationToken);
            cache.Lines[newBlob] = lines;
        }

        // A wrong mapping must report the lines as changed rather than point at other code.
        return mapped.EndLine > lines.Count || lines.Slice(mapped.StartLine, mapped.EndLine) != code ? null : mapped;
    }

    private static bool SamePlace(ThreadPosition left, ThreadPosition right) =>
        left.Commit == right.Commit
        && left.File == right.File
        && left.StartLine == right.StartLine
        && left.EndLine == right.EndLine
        && left.Blob == right.Blob
        && left.WorkingTree == right.WorkingTree;

    /// <summary>The path the review shows for a file that has <paramref name="basePath"/> at the merge base.</summary>
    internal static string ReviewPathOfBaseFile(ReviewSnapshot snapshot, string basePath) =>
        snapshot.Files.FirstOrDefault(
            file => file.Status != ChangeStatus.Added && (file.OldPath ?? file.Path) == basePath)?.Path ?? basePath;
}
