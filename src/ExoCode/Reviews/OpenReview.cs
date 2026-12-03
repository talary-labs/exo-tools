using Exo.Platform.Conversations;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>A review the process is serving: its latest comparison, its saved state and its feedback signal.</summary>
public sealed class OpenReview(string id, ReviewTarget target, ReviewSnapshot snapshot, ReviewStateStore store) : IDisposable
{
    private readonly SemaphoreSlim stateLock = new(1, 1);
    private readonly Lock treeGate = new();
    private readonly ReviewState state = store.Load();
    private volatile ReviewSnapshot snapshot = snapshot;
    private TaskCompletionSource feedbackSignal = NewSignal();
    private AgentPresence? presence;
    private TreeFile[]? tree;
    private ReviewSnapshot? treeSnapshot;
    private WorkingTreeWatcher? watcher;

    public string Id { get; } = id;

    public ReviewTarget Target { get; private set; } = target;

    public ReviewSnapshot Snapshot => snapshot;

    /// <summary>The branch's Azure DevOps pull request and its threads.</summary>
    public PullRequestLink AzureDevOps { get; } = new();

    /// <summary>The saved state; read or change it only while holding <see cref="LockAsync"/>.</summary>
    internal ReviewState State => state;

    /// <summary>Completes when a batch is sent, the review is finished or closed; read it under the lock.</summary>
    internal Task FeedbackSignal => feedbackSignal.Task;

    /// <summary>Serializes rebuilds of the comparison.</summary>
    internal SemaphoreSlim RebuildGate { get; } = new(1, 1);

    /// <summary>When the comparison was last rebuilt, as a <see cref="TimeProvider"/> timestamp.</summary>
    internal long LastRebuiltAt { get; set; }

    /// <summary>The mode the developer or the agent last asked for.</summary>
    internal ReviewMode RequestedMode { get; set; } = ReviewMode.WorkingTree;

    /// <summary>Whether the working tree is being watched for changes.</summary>
    internal bool Watching => Volatile.Read(ref watcher) is not null;

    /// <summary>Whether an agent is waiting for feedback right now, or its watch command is checking for it.</summary>
    public bool AgentWaiting => Volatile.Read(ref presence)?.Waiting ?? false;

    /// <summary>The last batch the agent took, as the agent status event reports it.</summary>
    internal string? LastDeliveredBatchId { get; set; }

    /// <summary>Takes the lock that guards every read and change of <see cref="State"/>.</summary>
    public async Task<IDisposable> LockAsync(CancellationToken cancellationToken)
    {
        await stateLock.WaitAsync(cancellationToken);
        return new Releaser(stateLock);
    }

    /// <summary>Whether another running session holds the branch now; checked before every save.</summary>
    internal Func<bool>? HeldElsewhere { get; init; }

    /// <summary>Set once another session took the review over; this process then never saves it again.</summary>
    internal bool TakenOver { get; private set; }

    /// <summary>Set once the page and waiting agents were told the review was taken over.</summary>
    internal bool TakeoverAnnounced { get; set; }

    /// <summary>Writes the state to disk; call under the lock.</summary>
    /// <exception cref="ReviewRequestException">Another session took the review over, so its file is no longer ours.</exception>
    internal void Save()
    {
        if (!TakenOver && HeldElsewhere?.Invoke() == true)
        {
            MarkTakenOver();
        }

        if (TakenOver)
        {
            throw ReviewRequestException.TakenOver(Id);
        }

        store.Save(state);
    }

    /// <summary>Closes the review in memory only, because its file now belongs to the session that took it over; call under the lock.</summary>
    internal void MarkTakenOver()
    {
        TakenOver = true;
        state.Closed = true;
    }

    /// <summary>Wakes every waiting agent; call under the lock after the change is saved.</summary>
    internal void SignalFeedback()
    {
        var signal = feedbackSignal;
        feedbackSignal = NewSignal();
        signal.TrySetResult();
    }

    /// <summary>Counts the agent's waits and checks; the first call says how a change is announced.</summary>
    internal AgentPresence Presence(Func<AgentPresence> create) => LazyInitializer.EnsureInitialized(ref presence, create);

    /// <summary>Whether the developer ticked the file at its current content; call under the lock.</summary>
    internal bool IsViewedUnlocked(ChangedFile file) =>
        state.Viewed.TryGetValue(file.Path, out var value) && value == ViewedKey(file);

    /// <summary>Ticks or unticks a changed file; false when the path is not a changed file.</summary>
    /// <exception cref="ReviewRequestException">The review is closed or was taken over.</exception>
    public async Task<bool> SetViewedAsync(string path, bool viewed, CancellationToken cancellationToken)
    {
        using (await LockAsync(cancellationToken))
        {
            if (state.Closed)
            {
                throw ReviewRequestException.NotOpen(this);
            }

            if (Snapshot.FindFile(path) is not { } file)
            {
                return false;
            }

            if (viewed)
            {
                state.Viewed[path] = ViewedKey(file);
            }
            else
            {
                state.Viewed.Remove(path);
            }

            Save();
            return true;
        }
    }

    /// <summary>Saves the newest commit the developer saw on the Commits tab and returns the one saved before.</summary>
    /// <exception cref="ReviewRequestException">The review was taken over.</exception>
    public async Task<string?> SeeCommitsAsync(string commit, CancellationToken cancellationToken)
    {
        using (await LockAsync(cancellationToken))
        {
            var before = state.CommitsSeen;
            if (before != commit)
            {
                state.CommitsSeen = commit;
                Save();
            }

            return before;
        }
    }

    /// <summary>Every file on the branch side: in the branch tip, or in the working tree in working tree mode.</summary>
    public async Task<IReadOnlyList<TreeFile>> TreeAsync(GitReader git, CancellationToken cancellationToken)
    {
        var current = Snapshot;
        lock (treeGate)
        {
            if (tree is not null && treeSnapshot is { } cached && SameTree(cached, current))
            {
                return tree;
            }
        }

        IReadOnlyList<TreeFile> files = current.Mode == ReviewMode.WorkingTree
            ? WorkingTreeFiles(await git.ListTreeAsync(current.RepoRoot, current.MergeBase, cancellationToken), current)
            : await git.ListTreeAsync(current.RepoRoot, current.Head, cancellationToken);
        lock (treeGate)
        {
            tree = [.. files];
            treeSnapshot = current;
            return tree;
        }
    }

    /// <summary>Watches the working tree with <paramref name="next"/>, or stops watching when it is null.</summary>
    internal void Watch(WorkingTreeWatcher? next) => Interlocked.Exchange(ref watcher, next)?.Dispose();

    public void Dispose() => Watch(null);

    internal void Replace(ReviewSnapshot next) => snapshot = next;

    internal void Retarget(ReviewTarget next) => Target = next;

    private static bool SameTree(ReviewSnapshot left, ReviewSnapshot right) =>
        left.Mode == right.Mode
        && left.Head == right.Head
        && (left.Mode == ReviewMode.Committed || (left.MergeBase == right.MergeBase && left.WorkingTreeVersion == right.WorkingTreeVersion));

    // Files the review does not list are the same in the working tree as at the merge base.
    private static List<TreeFile> WorkingTreeFiles(IReadOnlyList<TreeFile> mergeBaseTree, ReviewSnapshot current)
    {
        var removed = current.Files
            .Where(file => file.Status is ChangeStatus.Deleted or ChangeStatus.Renamed)
            .Select(file => file.OldPath ?? file.Path)
            .ToHashSet(StringComparer.Ordinal);
        var changed = current.Files
            .Where(file => file.HeadBlob is not null)
            .ToDictionary(file => file.Path, file => file.HeadBlob!, StringComparer.Ordinal);

        List<TreeFile> files = [];
        foreach (var file in mergeBaseTree)
        {
            if (!removed.Contains(file.Path) && !changed.ContainsKey(file.Path))
            {
                files.Add(file);
            }
        }

        files.AddRange(changed.Select(pair => new TreeFile(pair.Key, pair.Value)));
        files.Sort((left, right) => string.CompareOrdinal(left.Path, right.Path));
        return files;
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // The tick holds the blob it was given at, so it stops matching once the file changes.
    private static string ViewedKey(ChangedFile file) =>
        file.Status == ChangeStatus.Deleted ? $"deleted:{file.BaseBlob}" : file.HeadBlob!;

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}
