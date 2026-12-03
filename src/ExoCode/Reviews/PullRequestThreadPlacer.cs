using Microsoft.Extensions.Logging;
using ExoCode.AzureDevOps;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>Places Azure DevOps threads, reported on the pull request's commits, on the review's local commits.</summary>
public sealed class PullRequestThreadPlacer(GitReader git, ThreadReanchorer reanchorer, ILogger<PullRequestThreadPlacer> logger)
{
    /// <summary>
    /// Follows each thread from its reported commit to the local head (or merge base for the base side), outdating
    /// it when its lines changed. With <paramref name="fetchMissing"/>, reported commits missing locally are fetched first.
    /// </summary>
    public async Task<IReadOnlyList<PlacedAdoThread>> PlaceAsync(
        ReviewSnapshot snapshot,
        IReadOnlyList<AzureDevOpsThread> threads,
        bool fetchMissing,
        CancellationToken cancellationToken)
    {
        var root = snapshot.RepoRoot;
        var present = await FindCommitsAsync(root, threads, fetchMissing, cancellationToken);
        var changes = new ChangesCache();
        var blobLines = new Dictionary<(string Commit, string Path), BlobLines?>();
        List<PlacedAdoThread> placed = [];

        foreach (var thread in threads)
        {
            if (thread is not { Side: { } side, Commit: { } commit, File: { } file, StartLine: { } start, EndLine: { } end })
            {
                placed.Add(new PlacedAdoThread(thread, thread.File, null, null, null, Outdated: false));
                continue;
            }

            var reviewSide = side == AzureDevOpsSide.Head ? ReviewSide.Head : ReviewSide.Base;
            string? code = null;
            ThreadPosition? position = null;
            if (present.Contains(commit))
            {
                try
                {
                    if (!blobLines.TryGetValue((commit, file), out var lines))
                    {
                        var blob = await git.BlobAtAsync(root, commit, file, cancellationToken);
                        lines = blob is null ? null : await BlobLines.ReadAsync(git, root, blob, cancellationToken);
                        blobLines[(commit, file)] = lines;
                    }

                    if (lines is not null && start >= 1 && end <= lines.Count)
                    {
                        code = lines.Slice(start, end);
                        var reported = new ThreadPosition { Commit = commit, File = file, StartLine = start, EndLine = end };
                        var newCommit = reviewSide == ReviewSide.Head ? snapshot.Head : snapshot.MergeBase;
                        position = await reanchorer.FollowAsync(root, reported, code, newCommit, changes, cancellationToken);
                    }
                }
                catch (GitCommandException exception)
                {
                    logger.LogWarning(exception, "Could not place Azure DevOps thread {ThreadId}; marking it outdated", thread.Id);
                    position = null;
                }
            }

            var anchor = new AnchorView(commit, file, start, end, code);
            placed.Add(position is null
                ? new PlacedAdoThread(thread, file, reviewSide, null, anchor, Outdated: true)
                : new PlacedAdoThread(
                    thread,
                    reviewSide == ReviewSide.Head ? position.File : ThreadReanchorer.ReviewPathOfBaseFile(snapshot, position.File),
                    reviewSide,
                    position,
                    anchor,
                    Outdated: false));
        }

        return placed;
    }

    private async Task<HashSet<string>> FindCommitsAsync(
        string root, IReadOnlyList<AzureDevOpsThread> threads, bool fetchMissing, CancellationToken cancellationToken)
    {
        HashSet<string> present = [];
        List<string> missing = [];
        foreach (var commit in threads.Where(thread => thread.Side is not null).Select(thread => thread.Commit).OfType<string>().Distinct())
        {
            (await git.CommitExistsAsync(root, commit, cancellationToken) ? present : (ICollection<string>)missing).Add(commit);
        }

        if (!fetchMissing || missing.Count == 0)
        {
            return present;
        }

        // One fetch fails as a whole when any commit is unknown to the remote, so retry them one by one.
        if (!await git.FetchCommitsAsync(root, missing, cancellationToken) && missing.Count > 1)
        {
            foreach (var commit in missing)
            {
                await git.FetchCommitsAsync(root, [commit], cancellationToken);
            }
        }

        foreach (var commit in missing)
        {
            if (await git.CommitExistsAsync(root, commit, cancellationToken))
            {
                present.Add(commit);
            }
        }

        return present;
    }
}
