using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using ExoCode.AzureDevOps;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>An opened review and the address that shows it.</summary>
public sealed record OpenedReview(string Id, Uri Url);

/// <param name="WatchWorkingTree">Whether working tree reviews watch their files; off, they rely on the periodic rebuild.</param>
/// <param name="SafetyRebuildInterval">How often a working tree review is rebuilt even without file events.</param>
/// <param name="SessionRunning">Whether the process of a session file still runs; the tests pass a fake.</param>
/// <param name="PullRequestRefreshInterval">How old the pull request comments may get before they are fetched again.</param>
public sealed record ReviewRegistryOptions(
    bool WatchWorkingTree = true,
    TimeSpan? SafetyRebuildInterval = null,
    Func<SessionInfo, bool>? SessionRunning = null,
    TimeSpan? PullRequestRefreshInterval = null)
{
    public static readonly TimeSpan DefaultSafetyRebuildInterval = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan DefaultPullRequestRefreshInterval = TimeSpan.FromMinutes(5);

    public TimeSpan SafetyRebuild => SafetyRebuildInterval ?? DefaultSafetyRebuildInterval;

    public TimeSpan PullRequestRefresh => PullRequestRefreshInterval ?? DefaultPullRequestRefreshInterval;

    public bool Running(SessionInfo session) => SessionRunning?.Invoke(session) ?? session.ProcessRunning();
}

/// <summary>Owns the reviews this process serves.</summary>
public sealed class ReviewRegistry(
    GitReader git,
    ReviewBuilder builder,
    ThreadReanchorer reanchorer,
    IReviewServer server,
    ReviewEvents events,
    PullRequestSync pullRequests,
    BranchSessions sessions,
    ILogger<ReviewRegistry> logger,
    TimeProvider? time = null,
    ReviewRegistryOptions? options = null) : IDisposable
{
    private readonly ConcurrentDictionary<string, OpenReview> reviews = new();
    private readonly SemaphoreSlim openGate = new(1, 1);
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private readonly ReviewRegistryOptions settings = options ?? new ReviewRegistryOptions();

    /// <summary>A new open review, loaded from its file; a claim it took is released when it fails to load.</summary>
    private async Task<OpenReview> CreateAsync(
        ReviewTarget target, string id, ReviewSnapshot snapshot, ReviewMode requested, bool claim, CancellationToken cancellationToken)
    {
        var location = target.Location;
        OpenReview? review = null;
        try
        {
            if (claim)
            {
                // Claimed before the state is read, so the other session saves nothing this one does not see.
                await server.EnsureStartedAsync(cancellationToken);
                sessions.Claim(target, id);
            }

            var store = new ReviewStateStore(location.GitDir, target.Branch, logger, time);
            review = new OpenReview(id, target, snapshot, store)
            {
                RequestedMode = requested,
                HeldElsewhere = () => sessions.OtherHolder(location.GitDir, target.Branch) is not null,
            };
            using (await review.LockAsync(cancellationToken))
            {
                if (review.State.Closed)
                {
                    review.State.Closed = false;
                    review.State.WithdrawFinish(clock.GetUtcNow().UtcDateTime);
                    review.Save();
                }
            }

            // A review saved by an earlier session may hold threads written on older commits.
            await ApplyAsync(review, snapshot, reopen: false, requested, force: true, cancellationToken);
            return review;
        }
        catch
        {
            if (claim)
            {
                sessions.Release(target, id);
            }

            review?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Opens a review of <paramref name="branch"/> (default: the checked-out branch) against
    /// <paramref name="baseBranch"/> (default: the repo's default branch), reopening it when it is already open or closed.
    /// </summary>
    public Task<OpenedReview> OpenAsync(
        string repoPath, string? branch, string? baseBranch, CancellationToken cancellationToken) =>
        OpenAsync(repoPath, branch, baseBranch, null, takeOver: false, cancellationToken);

    /// <summary>
    /// Opens a review as <see cref="OpenAsync(string, string?, string?, CancellationToken)"/> does, in
    /// <paramref name="mode"/> (default: the mode the open review has, else working tree). A branch that is not checked
    /// out is shown in committed mode. With <paramref name="takeOver"/>, a review another session has open moves to this one.
    /// </summary>
    /// <exception cref="BranchInUseException">Another running session has the branch open and <paramref name="takeOver"/> is false.</exception>
    public async Task<OpenedReview> OpenAsync(
        string repoPath, string? branch, string? baseBranch, ReviewMode? mode, bool takeOver, CancellationToken cancellationToken)
    {
        var location = await git.LocateAsync(repoPath, cancellationToken);
        if (branch is null)
        {
            branch = await git.CurrentBranchAsync(location.Root, cancellationToken)
                ?? throw new ExoCodeException("HEAD is detached. Name the branch to review.");
        }
        else if (!await git.BranchExistsAsync(location.Root, branch, cancellationToken))
        {
            throw new ExoCodeException($"Branch '{branch}' does not exist in '{location.Root}'.");
        }

        var target = new ReviewTarget(location, branch, baseBranch);
        var id = ReviewId.For(location.Root, branch);
        var holder = sessions.OtherHolder(location.GitDir, branch);
        if (holder is not null && !takeOver)
        {
            throw new BranchInUseException(branch, holder.StartedAt);
        }

        var requested = mode ?? reviews.GetValueOrDefault(id)?.RequestedMode ?? ReviewMode.WorkingTree;
        var snapshot = await builder.OpenAsync(target, requested, cancellationToken);

        OpenReview review;
        await openGate.WaitAsync(cancellationToken);
        try
        {
            // A copy another session took over is stale; the review is opened afresh from its file.
            if (reviews.TryGetValue(id, out var stale) && (stale.TakenOver || holder is not null))
            {
                await HandOverAsync(stale, cancellationToken);
                reviews.TryRemove(id, out _);
                stale.Dispose();
            }

            // A closed copy may be older than its file, which another session can change once this one closes it.
            if (reviews.TryGetValue(id, out var closed) && await IsClosedAsync(closed, cancellationToken))
            {
                reviews.TryRemove(id, out _);
                closed.Dispose();
            }

            if (reviews.TryGetValue(id, out var existing))
            {
                review = existing;
                review.Retarget(target);
                review.RequestedMode = requested;
                await ApplyAsync(review, snapshot, reopen: true, requested, force: false, cancellationToken);
            }
            else
            {
                review = await CreateAsync(target, id, snapshot, requested, claim: holder is not null, cancellationToken);
                reviews[id] = review;
            }

            review.LastRebuiltAt = clock.GetTimestamp();
        }
        finally
        {
            openGate.Release();
        }

        // The pull request link is part of the answer; its threads arrive later over the event stream.
        await pullRequests.Start(review).LookedUp.WaitAsync(cancellationToken);

        await server.EnsureStartedAsync(cancellationToken);
        UpdateWatcher(review);
        sessions.Claim(review.Target, review.Id);
        logger.LogInformation(
            "Opened review {ReviewId} of {Branch} against {Base} in {Repo} ({Mode})",
            id, branch, snapshot.Base, location.Root, snapshot.Mode);
        return new OpenedReview(id, server.ReviewUrl(id));
    }

    public OpenReview? Find(string reviewId) => reviews.GetValueOrDefault(reviewId);

    /// <summary>Every review this process serves, which is every review the session opened.</summary>
    public IReadOnlyList<OpenReview> All => [.. reviews.Values];

    /// <summary>
    /// Rebuilds every open review whose branch tip moved, and every working tree review not rebuilt for the safety
    /// interval, and announces what changed.
    /// </summary>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        foreach (var review in reviews.Values)
        {
            try
            {
                if (review.TakeoverAnnounced)
                {
                    continue;
                }

                if (review.TakenOver || review.HeldElsewhere?.Invoke() == true)
                {
                    await HandOverAsync(review, cancellationToken);
                    continue;
                }

                var due = review.RequestedMode == ReviewMode.WorkingTree
                    && clock.GetElapsedTime(review.LastRebuiltAt) >= settings.SafetyRebuild;
                await RefreshAsync(review, rebuild: due, cancellationToken);
                await RefetchPullRequestWhenDueAsync(review, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Could not refresh review {ReviewId}", review.Id);
            }
        }
    }

    /// <summary>
    /// Fetches the pull request comments of an open review again once they are older than the refresh interval, while
    /// a page shows the review.
    /// </summary>
    private async Task RefetchPullRequestWhenDueAsync(OpenReview review, CancellationToken cancellationToken)
    {
        // Only states a later fetch can change on its own; a missing az or login needs the developer first.
        var current = review.AzureDevOps.Current;
        if (current is not { Loading: false, FetchedAt: { } fetchedAt, State: AzureDevOpsState.Ok or AzureDevOpsState.NoPullRequest or AzureDevOpsState.Error }
            || clock.GetUtcNow().UtcDateTime - fetchedAt < settings.PullRequestRefresh
            || events.SubscriberCount(review.Id) == 0)
        {
            return;
        }

        using (await review.LockAsync(cancellationToken))
        {
            if (review.State.Closed)
            {
                return;
            }
        }

        pullRequests.Start(review);
    }

    /// <summary>Rebuilds the review when its branch tip moved; false when it did not move or the review is closed.</summary>
    public Task<bool> RefreshAsync(OpenReview review, CancellationToken cancellationToken) =>
        RefreshAsync(review, rebuild: false, cancellationToken);

    /// <summary>Rebuilds the review, in working tree mode even when its branch tip did not move; false when nothing changed.</summary>
    public Task<bool> RefreshNowAsync(OpenReview review, CancellationToken cancellationToken) =>
        RefreshAsync(review, rebuild: review.RequestedMode == ReviewMode.WorkingTree, cancellationToken);

    /// <summary>Switches the review between the working tree and committed code.</summary>
    /// <exception cref="ReviewRequestException">The review is closed, or the working tree was asked for a branch that is not checked out.</exception>
    public async Task SetModeAsync(OpenReview review, ReviewMode mode, CancellationToken cancellationToken)
    {
        if (mode == ReviewMode.WorkingTree
            && await git.CurrentBranchAsync(review.Target.Location.Root, cancellationToken) != review.Target.Branch)
        {
            throw ReviewRequestException.Conflict(
                ReviewSnapshot.BranchNotCheckedOut, $"Branch '{review.Target.Branch}' is not checked out in its working tree.");
        }

        using (await review.LockAsync(cancellationToken))
        {
            if (review.State.Closed)
            {
                throw ReviewRequestException.NotOpen(review);
            }

            review.RequestedMode = mode;
            review.State.Mode = mode;
            review.Save();
        }

        UpdateWatcher(review);
        await RefreshAsync(review, rebuild: true, cancellationToken);
    }

    /// <summary>Closes the review: its page stops taking comments and waiting agents are released.</summary>
    public async Task CloseAsync(OpenReview review, CancellationToken cancellationToken)
    {
        using (await review.LockAsync(cancellationToken))
        {
            if (review.State.Closed)
            {
                throw ReviewRequestException.NotOpen(review);
            }

            review.State.Closed = true;
            review.Save();
            review.SignalFeedback();
        }

        review.Watch(null);
        sessions.Release(review);
        events.Publish(new ReviewClosed(review.Id));
    }

    /// <summary>Deletes the session files of every review, so no watcher looks for a server that is stopping.</summary>
    public void DeleteSessionFiles()
    {
        foreach (var review in reviews.Values)
        {
            sessions.Release(review);
        }
    }

    public void Dispose()
    {
        foreach (var review in reviews.Values)
        {
            review.Dispose();
        }

        DeleteSessionFiles();
    }

    /// <param name="rebuild">True to compare again even when the branch tip did not move.</param>
    internal async Task<bool> RefreshAsync(OpenReview review, bool rebuild, CancellationToken cancellationToken)
    {
        using (await review.LockAsync(cancellationToken))
        {
            if (review.State.Closed)
            {
                return false;
            }
        }

        await review.RebuildGate.WaitAsync(cancellationToken);
        try
        {
            if (!rebuild)
            {
                var head = await git.BranchTipAsync(review.Target.Location.Root, review.Target.Branch, cancellationToken);
                if (head is null || head == review.Snapshot.Head)
                {
                    return false;
                }
            }

            var mode = review.RequestedMode;
            var snapshot = await builder.RebuildAsync(review.Target, review.Snapshot, mode, cancellationToken);
            review.LastRebuiltAt = clock.GetTimestamp();
            if (!snapshot.ChangedFrom(review.Snapshot, includeNotices: true))
            {
                return false;
            }

            await ApplyAsync(review, snapshot, reopen: false, mode, force: false, cancellationToken);
            await pullRequests.ReplaceAsync(review, cancellationToken);
            logger.LogInformation(
                "Review {ReviewId} moved to {Head} ({Mode} {Version})", review.Id, snapshot.Head, snapshot.Mode, snapshot.WorkingTreeVersion);
            return true;
        }
        finally
        {
            review.RebuildGate.Release();
        }
    }

    private async Task ApplyAsync(
        OpenReview review,
        ReviewSnapshot snapshot,
        bool reopen,
        ReviewMode requested,
        bool force,
        CancellationToken cancellationToken)
    {
        var moved = force || snapshot.ChangedFrom(review.Snapshot, includeNotices: false);
        ReanchorResult reanchored;
        var reopened = false;

        using (await review.LockAsync(cancellationToken))
        {
            reanchored = await reanchorer.ReanchorAsync(review, snapshot, cancellationToken);
            if (reopen && review.State.Closed)
            {
                review.State.Closed = false;
                review.State.WithdrawFinish(clock.GetUtcNow().UtcDateTime);
                reopened = true;
            }

            var modeChanged = review.State.Mode != requested;
            review.State.Mode = requested;
            if (reanchored.Changed || reopened || modeChanged)
            {
                review.Save();
            }

            review.Replace(snapshot);
        }

        if (moved || reopened)
        {
            events.Publish(new ReviewUpdated(review.Id, snapshot.Head));
        }

        if (reanchored.Changed)
        {
            events.Publish(new ThreadsUpdated(review.Id, "reanchored"));
        }
    }

    private void UpdateWatcher(OpenReview review)
    {
        var wanted = settings.WatchWorkingTree && review.RequestedMode == ReviewMode.WorkingTree;
        if (!wanted)
        {
            review.Watch(null);
        }
        else if (!review.Watching)
        {
            review.Watch(new WorkingTreeWatcher(
                review.Target.Location.Root,
                () => RefreshAsync(review, rebuild: true, CancellationToken.None),
                logger));
        }
    }

    /// <summary>Whether the review is closed, read under its lock.</summary>
    private static async Task<bool> IsClosedAsync(OpenReview review, CancellationToken cancellationToken)
    {
        using (await review.LockAsync(cancellationToken))
        {
            return review.State.Closed;
        }
    }

    /// <summary>Stops serving a review another session took over, and tells its page and waiting agents.</summary>
    private async Task HandOverAsync(OpenReview review, CancellationToken cancellationToken)
    {
        using (await review.LockAsync(cancellationToken))
        {
            if (review.TakeoverAnnounced)
            {
                return;
            }

            review.MarkTakenOver();
            review.TakeoverAnnounced = true;
            review.SignalFeedback();
        }

        review.Watch(null);
        events.Publish(new ReviewClosed(review.Id, TakenOver: true));
        logger.LogInformation("Review {ReviewId} was taken over by another ExoCode session", review.Id);
    }
}
