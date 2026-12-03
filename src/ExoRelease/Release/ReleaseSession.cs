using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Exo.Platform.Conversations;
using ExoRelease.AzureDevOps;
using ExoRelease.Git;
using Microsoft.Extensions.Logging;

namespace ExoRelease.Release;

/// <summary>Where ExoRelease keeps its state: on this machine, never in a repo.</summary>
public sealed class ReleaseOptions
{
    public const string StateDirVariable = "EXO_STATE_DIR";

    /// <summary>The tool's folder; each Claude session keeps its state in its own folder inside it.</summary>
    public string ToolFolder { get; init; } = DefaultToolFolder();

    public string? SessionId { get; init; } = SessionFolders.CurrentSessionId();

    public string StateDir => SessionFolders.For(ToolFolder, SessionId);

    /// <summary>How long a session folder no process holds is kept after its last change.</summary>
    public TimeSpan SessionLifetime { get; init; } = TimeSpan.FromDays(30);

    /// <summary>How many recent runs of each pipeline are read.</summary>
    public int RunsPerPipeline { get; init; } = 6;

    /// <summary>How long the list of a repo's pipelines is kept before it is read again.</summary>
    public TimeSpan DefinitionsLifetime { get; init; } = TimeSpan.FromMinutes(10);

    public static string DefaultToolFolder() =>
        Environment.GetEnvironmentVariable(StateDirVariable) is { Length: > 0 } dir
            ? Path.Combine(dir, "exorelease")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Exo", "exorelease");
}

/// <summary>A tool request that was refused, with a message for the developer or the agent.</summary>
public sealed class ReleaseException(string code, string message, bool notFound = false) : ExoException(message)
{
    public string Code { get; } = code;

    public bool NotFound { get; } = notFound;
}

/// <summary>
/// The one ExoRelease session of this process: the repos it works on, the changes it watches, what it last read of
/// their pipelines, and its conversation with the agent. Every change to the saved state goes through the
/// conversation's lock, so the file is never written half way through a change.
/// </summary>
public sealed class ReleaseSession : IExoSessions, IAsyncDisposable
{
    private readonly IPipelineClient pipelines;
    private readonly IRepoGit git;
    private readonly TimeProvider time;
    private readonly ReleaseOptions options;
    private readonly ILogger<ReleaseSession> logger;
    private readonly JsonFileStore<ReleaseState> store;
    private readonly ReleaseState state;
    private readonly ConcurrentDictionary<string, RepoSnapshot> snapshots = new();
    private readonly RepoReader reader;
    private readonly SemaphoreSlim refreshing = new(1, 1);
    private bool claimed;

    public ReleaseSession(
        IPipelineClient pipelines, IRepoGit git, TimeProvider time, ReleaseOptions options, ReleaseEvents events, ILogger<ReleaseSession> logger)
    {
        this.pipelines = pipelines;
        this.git = git;
        this.time = time;
        this.options = options;
        this.logger = logger;
        reader = new RepoReader(pipelines, time, options, logger);
        store = new JsonFileStore<ReleaseState>(Path.Combine(options.StateDir, "state.json"), ReleaseState.CurrentVersion, () => new ReleaseState(), logger, time);
        state = store.Load();
        var id = Guid.NewGuid().ToString("N")[..12];
        Session = new ExoSession(id, new Conversation(state.Conversation, time, () => store.Save(state), what =>
            events.Publish(ReleaseEvent.For(id, what, Session?.AgentWaiting ?? false))), time);
        // Saved repos and their watches outlive the agent that opened them; a new agent hears only about repos it opens.
        Session.LimitNoticesToAgentContexts();
        Session.OnFinish = FinishAsync;
        foreach (var repo in state.Repos)
        {
            Session.AddContext(ContextOf(repo));
        }
    }

    public ExoSession Session { get; }

    public string ClaimPath => Path.Combine(options.StateDir, "claim.json");

    /// <summary>True once another process took the session over; this one then stops reading and changing.</summary>
    public bool TakenOver { get; private set; }

    /// <summary>True once this process holds the saved state, which happens when the agent or the developer opens ExoRelease.</summary>
    public bool Claimed => claimed;

    /// <summary>How many completed runs' timelines are kept, for tests.</summary>
    internal int CachedTimelines => reader.CachedTimelines;

    public ExoSession? Find(string? sessionId) => sessionId is null || sessionId == Session.Id ? Session : null;

    /// <summary>Records this process as the holder of the saved state, refusing when another running process holds it.</summary>
    public void Claim(int port, string token, bool takeOver)
    {
        if (TakenOver)
        {
            throw new ReleaseException(
                "taken-over",
                "Another session took ExoRelease over from this one. Ask the developer whether to take it back by restarting this session's ExoRelease.");
        }

        if (ToolClaim.OtherHolder(ClaimPath) is { } other && !takeOver)
        {
            throw new ReleaseException(
                "held-by-other-session",
                $"ExoRelease is open in another session (process {other.Pid}). Ask the developer, then call open_release again with takeOver: true to move it here.");
        }

        if (claimed)
        {
            return;
        }

        // Another process may have changed the saved state since this one started, so its work is read before taking over.
        Session.Conversation.ChangeAsync("contexts", _ =>
        {
            var saved = store.Load();
            state.Repos.Clear();
            state.Repos.AddRange(saved.Repos);
            state.Watches.Clear();
            state.Watches.AddRange(saved.Watches);
            state.Conversation.Threads.Clear();
            state.Conversation.Threads.AddRange(saved.Conversation.Threads);
            state.Conversation.Batches.Clear();
            state.Conversation.Batches.AddRange(saved.Conversation.Batches);
            state.Conversation.Notices.Clear();
            state.Conversation.Notices.AddRange(saved.Conversation.Notices);
            return true;
        }, CancellationToken.None).GetAwaiter().GetResult();
        foreach (var repo in Repos)
        {
            Session.AddContext(ContextOf(repo));
        }

        ToolClaim.Write(ClaimPath, new ClaimInfo(ClaimInfo.CurrentVersion, Environment.ProcessId, port, token, Session.Id, time.GetUtcNow().UtcDateTime));
        claimed = true;
        SessionFolders.Prune(options.ToolFolder, options.StateDir, options.SessionLifetime, time.GetUtcNow().UtcDateTime);
    }

    /// <summary>Notices when another running process took the state over, and closes this session so it changes nothing more.</summary>
    public void CheckClaim()
    {
        if (!claimed || TakenOver || ToolClaim.OtherHolder(ClaimPath) is null)
        {
            return;
        }

        TakenOver = true;
        Session.Close();
    }

    public IReadOnlyList<RepoRecord> Repos => Read(s => s.Repos.ToList());

    public RepoRecord? FindRepo(string repoId) => Read(s => s.Repos.FirstOrDefault(r => r.Id == repoId));

    public RepoSnapshot SnapshotOf(string repoId) => snapshots.GetValueOrDefault(repoId, RepoSnapshot.Empty);

    /// <summary>
    /// Adds the repo at <paramref name="path"/> to the session, or finds it, and lets its notices reach the agent. Every
    /// worktree of one Azure DevOps repo is the same repo.
    /// </summary>
    public async Task<RepoRecord> OpenRepoAsync(string path, CancellationToken cancellationToken)
    {
        var location = await git.LocateAsync(path, cancellationToken);
        var remote = AzureDevOpsRemote.Parse(location.OriginUrl)
            ?? throw new ReleaseException("not-azure-devops", $"{location.Root} is not an Azure DevOps repo: its origin is {location.OriginUrl ?? "missing"}.");
        var id = RepoId(location.Root);
        var repo = await ChangeAsync("contexts", s =>
        {
            var existing = s.Repos.FirstOrDefault(r => r.Id == id) ?? s.Repos.FirstOrDefault(r => r.AzureDevOps.WebUrl.Equals(remote.WebUrl, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                existing.Root = location.Root;
                return existing;
            }

            var added = new RepoRecord
            {
                Id = id,
                Root = location.Root,
                Name = remote.Repository,
                Organization = remote.Organization,
                Project = remote.Project,
                Repository = remote.Repository,
            };
            s.Repos.Add(added);
            return added;
        }, cancellationToken);

        Session.AddContext(ContextOf(repo));
        Session.AgentUses(repo.Id);
        await RefreshAsync(repo.Id, cancellationToken);
        return repo;
    }

    /// <summary>Reads the repo's pipelines and runs again, then tells the agent what changed for each watch.</summary>
    public async Task RefreshAsync(string repoId, CancellationToken cancellationToken)
    {
        if (FindRepo(repoId) is not { } repo || TakenOver)
        {
            return;
        }

        await refreshing.WaitAsync(cancellationToken);
        try
        {
            snapshots[repo.Id] = await ReadAsync(repo, cancellationToken);
        }
        finally
        {
            refreshing.Release();
        }

        Session.Conversation.Changed("pipelines");
        foreach (var watch in Read(s => s.Watches.Where(w => w.RepoId == repo.Id && !w.Stopped && !w.Abandoned).ToList()))
        {
            if (watch.AwaitingMerge && watch.PullRequestId is { } pullRequest)
            {
                await FollowPullRequestAsync(repo, watch, pullRequest, cancellationToken);
            }

            // A watch started before git or a run knew the commit's message is named after the message once a run has it.
            if (!watch.AwaitingMerge && watch.Title == WatchAnalysis.Short(watch.Commit)
                && SnapshotOf(repo.Id).Runs.Select(r => r.Run).FirstOrDefault(r => r.SourceVersion == watch.Commit && r.Message is not null) is { } named)
            {
                await ChangeAsync("watches", _ => watch.Title = named.Message!, cancellationToken);
            }

            await TellAgentAsync(repo, watch, cancellationToken);
        }
    }

    /// <summary>
    /// Keeps an active pull request's watch under the pull request's current name, and moves it onto its merge commit
    /// once it completes, or marks it abandoned.
    /// </summary>
    private async Task FollowPullRequestAsync(RepoRecord repo, WatchRecord watch, int pullRequest, CancellationToken cancellationToken)
    {
        PullRequestInfo info;
        try
        {
            info = await pipelines.GetPullRequestAsync(repo.AzureDevOps, pullRequest, cancellationToken);
        }
        catch (AzureDevOpsException exception)
        {
            logger.LogInformation("Could not read pull request {PullRequest}: {Message}", pullRequest, exception.Message);
            return;
        }

        if (info.Title.Length > 0 && info.Title != Read(_ => watch.Title))
        {
            await ChangeAsync("watches", _ => watch.Title = info.Title, cancellationToken);
        }

        if (info.Status == PullRequestStates.Completed && info.MergeCommit is { } merge)
        {
            await ChangeAsync("watches", _ =>
            {
                watch.Commit = merge;
                watch.PullRequestStatus = PullRequestStates.Completed;
                return true;
            }, cancellationToken);
        }
        else if (info.Status == PullRequestStates.Abandoned)
        {
            await ChangeAsync("watches", _ => watch.PullRequestStatus = PullRequestStates.Abandoned, cancellationToken);
        }
    }

    /// <summary>The title of a pull request, or null when it cannot be read; the merge message names it well enough then.</summary>
    private async Task<string?> PullRequestTitleAsync(RepoRecord repo, int pullRequest, CancellationToken cancellationToken)
    {
        try
        {
            return (await pipelines.GetPullRequestAsync(repo.AzureDevOps, pullRequest, cancellationToken)).Title;
        }
        catch (AzureDevOpsException exception)
        {
            logger.LogInformation("Could not read pull request {PullRequest}: {Message}", pullRequest, exception.Message);
            return null;
        }
    }

    public async Task<IReadOnlyList<PipelineRow>> OverviewAsync(string repoId, CancellationToken cancellationToken)
    {
        var repo = RequireRepo(repoId);
        var snapshot = SnapshotOf(repoId);
        // The newest watch that a pipeline carries is the one its row opens.
        var watchOf = new Dictionary<int, string>();
        foreach (var watch in Read(s => s.Watches.Where(w => w.RepoId == repoId && !w.Stopped).OrderByDescending(w => w.CreatedAt).ToList()))
        {
            var carrying = await WatchAnalysis.RunsOfAsync(watch, repo.Root, snapshot.Runs, snapshot.TriggeredRuns, git, cancellationToken);
            foreach (var definitionId in carrying.Select(c => c.Run.Run.DefinitionId))
            {
                watchOf.TryAdd(definitionId, watch.Id);
            }
        }

        return WatchAnalysis.OrderOverview(snapshot.Definitions.Select(d => WatchAnalysis.Overview(d, snapshot.Runs, repo.DefaultBranch, watchOf.GetValueOrDefault(d.Id), repo.Name)));
    }

    /// <summary>
    /// Starts watching a change: a pull request, active or completed, else a commit or the repo's HEAD. A commit that
    /// merged a pull request is watched as that pull request, and a change already watched is not watched twice.
    /// </summary>
    /// <param name="toldAgent">True when the agent asked for the watch and already gets its status, so only later changes are told.</param>
    public async Task<WatchRecord> WatchAsync(string repoId, string? commit, int? pullRequestId, bool toldAgent, CancellationToken cancellationToken)
    {
        var repo = RequireRepo(repoId);
        string? title = null;
        string? status = null;
        var resolved = "";
        if (pullRequestId is { } pr)
        {
            var info = await Read(() => pipelines.GetPullRequestAsync(repo.AzureDevOps, pr, cancellationToken));
            if (info.Status == PullRequestStates.Abandoned)
            {
                throw new ReleaseException("abandoned", $"Pull request {pr} was abandoned, so it will not be released.");
            }

            title = info.Title;
            status = info.Status == PullRequestStates.Completed ? PullRequestStates.Completed : PullRequestStates.Active;
            if (status == PullRequestStates.Completed)
            {
                resolved = info.MergeCommit ?? throw new ReleaseException("no-merge-commit", $"Pull request {pr} has no merge commit.");
            }
        }
        else
        {
            resolved = commit is not null
                ? await git.ResolveAsync(repo.Root, commit, cancellationToken) ?? (commit.Length == 40 ? commit : null)
                    ?? throw new ReleaseException("unknown-commit", $"Git does not know the commit {commit} in {repo.Root}. Fetch it first, or pass the full commit id.")
                : await git.ResolveAsync(repo.Root, "HEAD", cancellationToken)
                    ?? throw new ReleaseException("no-head", $"{repo.Root} has no commit checked out.");
            title = await git.SubjectAsync(repo.Root, resolved, cancellationToken)
                ?? SnapshotOf(repo.Id).Runs.Select(r => r.Run).FirstOrDefault(r => r.SourceVersion == resolved && r.Message is not null)?.Message
                ?? WatchAnalysis.Short(resolved);
            if (WatchAnalysis.PullRequestOf(title) is { } merged)
            {
                pullRequestId = merged;
                status = PullRequestStates.Completed;
                title = await PullRequestTitleAsync(repo, merged, cancellationToken) ?? title;
            }
        }

        bool Matches(WatchRecord w) => w.RepoId == repo.Id && !w.Stopped
            && ((resolved.Length > 0 && w.Commit == resolved) || (pullRequestId is { } id && WatchAnalysis.PullRequestOf(w) == id));
        var moved = Read(s => s.Watches.Any(Matches)) ? null : TakeFromEarlier(earlier => !earlier.Running, Matches);
        var watch = await ChangeAsync("watches", s =>
        {
            if (moved is not null)
            {
                s.Watches.Add(moved.Value.Watch);
                s.Conversation.Threads.AddRange(moved.Value.Threads);
            }

            var existing = s.Watches.FirstOrDefault(Matches);
            if (existing is not null)
            {
                // A watch saved from a merge commit takes the pull request and its title once it is known.
                existing.PullRequestId ??= pullRequestId;
                if (pullRequestId is not null && WatchAnalysis.PullRequestOf(existing.Title) is not null && WatchAnalysis.PullRequestOf(title) is null)
                {
                    existing.Title = title;
                }

                existing.PullRequestStatus ??= status;

                // A pull request watched while active may have merged since.
                if (existing.AwaitingMerge && resolved.Length > 0)
                {
                    existing.Commit = resolved;
                    existing.PullRequestStatus = PullRequestStates.Completed;
                }

                return existing;
            }

            var added = new WatchRecord
            {
                Id = $"w{Guid.NewGuid():N}"[..9],
                RepoId = repo.Id,
                Commit = resolved,
                Title = title,
                PullRequestId = pullRequestId,
                PullRequestStatus = status,
                CreatedAt = time.GetUtcNow().UtcDateTime,
            };
            s.Watches.Add(added);
            return added;
        }, cancellationToken);

        if (toldAgent)
        {
            var keys = OutcomeKeys(watch, await ViewAsync(watch, cancellationToken));
            await ChangeAsync("watches", _ =>
            {
                watch.Told.UnionWith(keys);
                return true;
            }, cancellationToken);
        }

        await TellAgentAsync(repo, watch, cancellationToken);
        return watch;
    }

    /// <summary>The watches of earlier sessions that are not stopped, newest session first.</summary>
    public IReadOnlyList<EarlierWatches> EarlierSessions() =>
    [
        .. SessionFolders.Earlier(options.ToolFolder, options.StateDir)
            .Select(earlier => (earlier, state: LoadEarlier(earlier)))
            .Where(e => e.state is not null)
            .Select(e => new EarlierWatches(
                e.earlier.Id,
                e.earlier.LastChanged,
                e.earlier.Running,
                [
                    .. e.state!.Watches.Where(w => !w.Stopped && !w.Abandoned).Select(w => EarlierWatchOf(w, e.state.Repos.FirstOrDefault(r => r.Id == w.RepoId))),
                ]))
            .Where(e => e.Watches.Count > 0),
    ];

    private static EarlierWatch EarlierWatchOf(WatchRecord watch, RepoRecord? repo)
    {
        var pullRequest = WatchAnalysis.PullRequestOf(watch);
        return new EarlierWatch(
            watch.Id, watch.Title, pullRequest, repo?.Name ?? watch.RepoId, pullRequest is { } id ? repo?.AzureDevOps.PullRequestUrl(id) : null);
    }

    /// <summary>Moves a watch of an earlier session that no running process holds into this session, with its repo and threads.</summary>
    public async Task<WatchRecord> BringInAsync(string earlierId, string watchId, CancellationToken cancellationToken)
    {
        var earlier = SessionFolders.FindEarlier(options.ToolFolder, options.StateDir, earlierId)
            ?? throw new ReleaseException("session-not-found", $"There is no earlier session {earlierId}.", notFound: true);
        if (earlier.Running)
        {
            throw new ReleaseException("session-running", "That session still runs ExoRelease. Its watch stays there; watch the change here to follow it too.");
        }

        var moved = TakeFromEarlier(e => e.Id == earlier.Id, w => w.Id == watchId, withRepo: true)
            ?? throw new ReleaseException("watch-not-found", $"Session {earlierId} has no watch {watchId}.", notFound: true);
        var watch = await ChangeAsync("watches", s =>
        {
            if (moved.Repo is { } repo && s.Repos.All(r => r.Id != repo.Id))
            {
                s.Repos.Add(repo);
            }

            s.Watches.Add(moved.Watch);
            s.Conversation.Threads.AddRange(moved.Threads);
            return moved.Watch;
        }, cancellationToken);
        if (FindRepo(watch.RepoId) is { } owner)
        {
            Session.AddContext(ContextOf(owner));
            Session.AgentUses(owner.Id);
            await RefreshAsync(owner.Id, cancellationToken);
        }

        return watch;
    }

    /// <summary>
    /// Takes the first matching watch out of an earlier session's saved state, with the threads on it. Saving the
    /// earlier state without it means only one session ever holds the watch.
    /// </summary>
    private (WatchRecord Watch, List<ConversationThread> Threads, RepoRecord? Repo)? TakeFromEarlier(
        Func<EarlierSession, bool> which, Func<WatchRecord, bool> matches, bool withRepo = false)
    {
        foreach (var earlier in SessionFolders.Earlier(options.ToolFolder, options.StateDir).Where(which))
        {
            var store = EarlierStore(earlier);
            ReleaseState saved;
            try
            {
                saved = store.Load();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ExoException)
            {
                logger.LogInformation("Could not read the earlier session {Session}: {Message}", earlier.Id, exception.Message);
                continue;
            }

            if (saved.Watches.FirstOrDefault(matches) is not { } watch)
            {
                continue;
            }

            var threads = saved.Conversation.Threads
                .Where(t => (t.ItemType == "watch" && t.ItemRef == watch.Id) || (t.ItemType == "stage" && t.ItemRef.StartsWith($"{watch.Id}/", StringComparison.Ordinal)))
                .ToList();
            saved.Watches.Remove(watch);
            saved.Conversation.Threads.RemoveAll(threads.Contains);
            store.Save(saved);
            return (watch, threads, withRepo ? saved.Repos.FirstOrDefault(r => r.Id == watch.RepoId) : null);
        }

        return null;
    }

    private ReleaseState? LoadEarlier(EarlierSession earlier)
    {
        try
        {
            return EarlierStore(earlier).Load();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ExoException)
        {
            logger.LogInformation("Could not read the earlier session {Session}: {Message}", earlier.Id, exception.Message);
            return null;
        }
    }

    private JsonFileStore<ReleaseState> EarlierStore(EarlierSession earlier) =>
        new(Path.Combine(earlier.Folder, "state.json"), ReleaseState.CurrentVersion, () => new ReleaseState(), logger, time);

    public WatchRecord RequireWatch(string watchId) => Read(s => WatchIn(s, watchId));

    /// <summary>The watch, read from <paramref name="current"/> by a caller that already holds the lock.</summary>
    private static WatchRecord WatchIn(ReleaseState current, string watchId) =>
        current.Watches.FirstOrDefault(w => w.Id == watchId)
        ?? throw new ReleaseException("watch-not-found", $"There is no watch {watchId}.", notFound: true);

    public IReadOnlyList<WatchRecord> Watches(string repoId) => Read(s => s.Watches.Where(w => w.RepoId == repoId).ToList());

    public async Task<WatchView> ViewAsync(WatchRecord watch, CancellationToken cancellationToken)
    {
        var repo = RequireRepo(watch.RepoId);
        var snapshot = SnapshotOf(repo.Id);
        var carrying = await WatchAnalysis.RunsOfAsync(watch, repo.Root, snapshot.Runs, snapshot.TriggeredRuns, git, cancellationToken);
        var view = Read(_ => WatchAnalysis.Watch(watch, carrying, repo.Name));
        return view with { PullRequestUrl = view.PullRequestId is { } id ? repo.AzureDevOps.PullRequestUrl(id) : null };
    }

    /// <summary>Stops every watch of the session and lets go of what was read, so nothing more is read from Azure DevOps.</summary>
    private async Task FinishAsync(CancellationToken cancellationToken)
    {
        await ChangeAsync("watches", s =>
        {
            s.Watches.ForEach(w => w.Stopped = true);
            return true;
        }, cancellationToken);
        snapshots.Clear();
        reader.Forget();
    }

    public Task StopWatchAsync(string watchId, CancellationToken cancellationToken) =>
        ChangeAsync("watches", s => WatchIn(s, watchId).Stopped = true, cancellationToken);

    /// <summary>Adds follow-ups the agent proposes; those that change things wait for the developer to confirm them.</summary>
    public Task<IReadOnlyList<FollowUp>> ProposeFollowUpsAsync(
        string watchId, IReadOnlyList<(string Outcome, string Text, bool ChangesThings)> proposals, string proposedBy, CancellationToken cancellationToken)
    {
        foreach (var (outcome, _, _) in proposals)
        {
            if (!Outcomes.All.Contains(outcome))
            {
                throw new ReleaseException("unknown-outcome", $"The outcome must be one of {string.Join(", ", Outcomes.All)}, not {outcome}.");
            }
        }

        return ChangeAsync("watches", s =>
        {
            var watch = WatchIn(s, watchId);
            var added = proposals.Select(p => new FollowUp
            {
                Id = $"f{Guid.NewGuid():N}"[..9],
                Outcome = p.Outcome,
                Text = p.Text.Trim(),
                ChangesThings = p.ChangesThings,
                Confirmed = proposedBy == AuthorKinds.Developer,
                ProposedBy = proposedBy,
            }).ToList();
            watch.FollowUps.AddRange(added);
            return (IReadOnlyList<FollowUp>)added;
        }, cancellationToken);
    }

    /// <summary>Only the developer confirms or edits a follow-up; the page is the only caller.</summary>
    public Task UpdateFollowUpAsync(string watchId, string followUpId, bool? confirmed, string? text, CancellationToken cancellationToken) =>
        ChangeAsync("watches", s =>
        {
            var followUp = FollowUpIn(s, watchId, followUpId);
            if (confirmed is { } value)
            {
                followUp.Confirmed = value;
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                followUp.Text = text.Trim();
            }

            return true;
        }, cancellationToken);

    public Task RemoveFollowUpAsync(string watchId, string followUpId, CancellationToken cancellationToken) =>
        ChangeAsync("watches", s =>
        {
            FollowUpIn(s, watchId, followUpId);
            return WatchIn(s, watchId).FollowUps.RemoveAll(f => f.Id == followUpId);
        }, cancellationToken);

    /// <summary>The agent marks a follow-up done; one that changes things must have been confirmed first.</summary>
    public Task<FollowUp> MarkFollowUpDoneAsync(string watchId, string followUpId, string? note, CancellationToken cancellationToken) =>
        ChangeAsync("watches", s =>
        {
            var followUp = FollowUpIn(s, watchId, followUpId);
            if (!followUp.MayRun)
            {
                throw new ReleaseException("not-confirmed", "The developer has not confirmed this follow-up. Ask them first; only they can confirm it, on the page.");
            }

            followUp.Done = true;
            followUp.DoneNote = note;
            return followUp;
        }, cancellationToken);

    public Task ClassifyFailureAsync(string watchId, string stageKey, string kind, string note, CancellationToken cancellationToken)
    {
        if (!FailureKinds.All.Contains(kind))
        {
            throw new ReleaseException("unknown-kind", $"The kind must be one of {string.Join(", ", FailureKinds.All)}, not {kind}.");
        }

        return ChangeAsync("watches", s => WatchIn(s, watchId).Classifications[stageKey] = new FailureClassification(kind, note), cancellationToken);
    }

    /// <summary>The developer says a failure marked covered is not; it shows as failed again and the agent is told.</summary>
    public async Task ReopenCoveredAsync(string watchId, string stageKey, CancellationToken cancellationToken)
    {
        var watch = RequireWatch(watchId);
        await ChangeAsync("watches", _ =>
        {
            watch.Reopened.Add(stageKey);
            // The failure was usually told before it was covered, so it is told again now that it counts.
            return watch.Told.Remove($"failed:{stageKey}");
        }, cancellationToken);
        await TellAgentAsync(RequireRepo(watch.RepoId), watch, cancellationToken);
    }

    /// <summary>The last lines of the failed step's log in a stage, or of the stage's last step when none failed.</summary>
    public async Task<StageLog> StageLogAsync(string repoId, string stageKey, int lines, CancellationToken cancellationToken)
    {
        var repo = RequireRepo(repoId);
        var (runId, stageId) = ParseStageKey(stageKey);
        var timeline = SnapshotOf(repoId).Timelines.GetValueOrDefault(runId)
            ?? await Read(() => pipelines.GetTimelineAsync(repo.AzureDevOps, runId, cancellationToken));
        var stage = timeline.FirstOrDefault(r => r.Type == "Stage" && (r.Identifier ?? r.Name) == stageId)
            ?? throw new ReleaseException("stage-not-found", $"Run {runId} has no stage {stageId}.", notFound: true);
        var steps = Descendants(timeline, stage.Id).Where(r => r.Type == "Task" && r.LogId is not null).ToList();
        var step = steps.LastOrDefault(r => r.Result == "failed") ?? steps.OrderBy(r => r.FinishTime ?? DateTimeOffset.MaxValue).LastOrDefault();
        if (step is null)
        {
            return new StageLog(stageKey, stage.Name, null, []);
        }

        var all = await Read(() => pipelines.GetLogAsync(repo.AzureDevOps, runId, step.LogId!.Value, cancellationToken));
        return new StageLog(stageKey, stage.Name, step.Name, [.. all.TakeLast(Math.Clamp(lines, 1, 2000)).Select(StripTimestamp)]);
    }

    /// <summary>The repo as the Session tab shows it, its level the worst of its watches.</summary>
    public async Task<RepoContextView> ContextViewAsync(RepoRecord repo, CancellationToken cancellationToken)
    {
        var snapshot = SnapshotOf(repo.Id);
        var summaries = new List<WatchSummary>();
        foreach (var watch in Watches(repo.Id).Where(w => !w.Stopped).OrderByDescending(w => w.CreatedAt))
        {
            var view = await ViewAsync(watch, cancellationToken);
            summaries.Add(new WatchSummary(watch.Id, watch.Commit, watch.Title, view.PullRequestId, view.Banner.Level, view.Banner.Text, view.Banner.Environments, view.PullRequestUrl));
        }

        summaries = [.. summaries.OrderBy(s => (int)s.Level)];
        var level = summaries.Count == 0 ? ContextLevel.Done : summaries.Min(s => s.Level);
        var line = summaries.Count switch
        {
            0 => "No change watched",
            1 => summaries[0].StatusLine,
            _ => $"{summaries.Count} changes · {summaries[0].StatusLine}",
        };
        if (snapshot.State != AzureDevOpsState.Ok)
        {
            level = ContextLevel.NeedsYou;
            line = snapshot.Message ?? "Could not read Azure DevOps";
        }

        return new RepoContextView(repo.Id, "repo", repo.Name, repo.Root, level, line, repo.AzureDevOps.WebUrl, repo.DefaultBranch,
            snapshot.State.ToContractValue(), snapshot.Message, snapshot.FetchedAt, summaries);
    }

    public async Task<SessionView> SessionViewAsync(CancellationToken cancellationToken)
    {
        var contexts = new List<RepoContextView>();
        foreach (var repo in Repos)
        {
            var context = await ContextViewAsync(repo, cancellationToken);
            // A repo whose watches all stopped shows again only when the agent opens it.
            if (context.Watches.Count > 0 || Session.AgentOpened(repo.Id))
            {
                contexts.Add(context);
            }
        }

        return new SessionView(Session.Id, Session.Closed, Session.AgentWaiting, contexts, Session.Finished);
    }

    public ValueTask DisposeAsync()
    {
        if (!TakenOver)
        {
            ToolClaim.Release(ClaimPath);
        }

        refreshing.Dispose();
        return ValueTask.CompletedTask;
    }

    public static string RepoId(string root) =>
        Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(root.Replace('\\', '/').TrimEnd('/').ToLowerInvariant())))[..12].ToLowerInvariant();

    public static (int RunId, string StageId) ParseStageKey(string stageKey)
    {
        var slash = stageKey.IndexOf('/');
        return slash > 0 && int.TryParse(stageKey[..slash], out var runId)
            ? (runId, stageKey[(slash + 1)..])
            : throw new ReleaseException("invalid-stage", $"{stageKey} is not a stage key of the form <runId>/<stage>.");
    }

    private async Task<RepoSnapshot> ReadAsync(RepoRecord repo, CancellationToken cancellationToken)
    {
        try
        {
            if (repo.RepositoryId is null)
            {
                var info = await pipelines.GetRepoAsync(repo.AzureDevOps, cancellationToken);
                await ChangeAsync("contexts", _ =>
                {
                    repo.RepositoryId = info.Id;
                    repo.DefaultBranch = info.DefaultBranch;
                    return true;
                }, cancellationToken);
                Session.AddContext(ContextOf(repo));
            }

            var watches = Read(s => s.Watches.Where(w => w.RepoId == repo.Id && !w.Stopped && !w.Abandoned).ToList());
            return await reader.ReadAsync(repo, watches, cancellationToken);
        }
        catch (AzureDevOpsException exception)
        {
            logger.LogWarning("Could not read the pipelines of {Repo}: {Message}", repo.Name, exception.Message);
            var last = SnapshotOf(repo.Id);
            return last with { State = exception.State, Message = exception.Message };
        }
    }

    /// <summary>Tells the agent each outcome of the watch it has not been told yet, with its follow-ups and, for a failure, the log.</summary>
    private async Task TellAgentAsync(RepoRecord repo, WatchRecord watch, CancellationToken cancellationToken)
    {
        if (watch.Stopped || watch.Abandoned || TakenOver)
        {
            return;
        }

        var view = await ViewAsync(watch, cancellationToken);
        var told = Read(_ => watch.Told.ToHashSet());
        foreach (var (key, outcome, row, stage) in OutcomesOf(watch, view).Where(o => !told.Contains(o.Key)))
        {
            StageLog? log = null;
            if (outcome == Outcomes.Failed && stage is not null)
            {
                try
                {
                    log = await StageLogAsync(repo.Id, stage.Key, 60, cancellationToken);
                }
                catch (Exception exception) when (exception is AzureDevOpsException or ReleaseException)
                {
                    logger.LogInformation("Could not read the log of {Stage}: {Message}", stage.Key, exception.Message);
                }
            }

            var (title, body) = NoticeText.Of(repo, watch, view, outcome, row, stage, log);
            // Marking it told and adding the notice is one change, so two refreshes at once cannot both tell it and a
            // cancelled request cannot mark it told without telling it.
            await Session.Conversation.TryNotifyAgentAsync(_ => watch.Told.Add(key), repo.Id, $"watch-{outcome}", title, body, CancellationToken.None);
        }
    }

    private static IReadOnlySet<string> OutcomeKeys(WatchRecord watch, WatchView view) => OutcomesOf(watch, view).Select(o => o.Key).ToHashSet();

    private static IEnumerable<(string Key, string Outcome, MapRow? Row, StageView? Stage)> OutcomesOf(WatchRecord watch, WatchView view)
    {
        if (watch.PullRequestStatus == PullRequestStates.Completed)
        {
            yield return ("merged", Outcomes.Merged, null, null);
        }

        var latest = view.Rows.GroupBy(r => r.DefinitionId).Select(g => g.Last()).ToList();
        foreach (var row in latest)
        {
            foreach (var stage in row.Stages)
            {
                switch (stage.State)
                {
                    case StageState.Failed:
                        yield return ($"failed:{stage.Key}", Outcomes.Failed, row, stage);
                        break;
                    case StageState.Waiting:
                        yield return ($"waiting:{stage.Key}", Outcomes.WaitingForApproval, row, stage);
                        break;
                    case StageState.Stuck:
                        yield return ($"stuck:{stage.Key}", Outcomes.Stuck, row, stage);
                        break;
                }
            }
        }

        // A failure the developer reopened counts even when a newer run of its pipeline came after it.
        foreach (var row in view.Rows.Except(latest))
        {
            foreach (var stage in row.Stages.Where(s => s.Reopened && s.State == StageState.Failed))
            {
                yield return ($"failed:{stage.Key}", Outcomes.Failed, row, stage);
            }
        }

        if (view.Released)
        {
            yield return ("released", Outcomes.Released, null, null);
        }
    }

    private RepoRecord RequireRepo(string repoId) =>
        FindRepo(repoId) ?? throw new ReleaseException("repo-not-found", $"The session has no repo {repoId}. Call open_release with its path first.", notFound: true);

    private static FollowUp FollowUpIn(ReleaseState current, string watchId, string followUpId) =>
        WatchIn(current, watchId).FollowUps.FirstOrDefault(f => f.Id == followUpId)
        ?? throw new ReleaseException("follow-up-not-found", $"Watch {watchId} has no follow-up {followUpId}.", notFound: true);

    private static IEnumerable<TimelineRecord> Descendants(IReadOnlyList<TimelineRecord> timeline, string id)
    {
        foreach (var child in timeline.Where(r => r.ParentId == id))
        {
            yield return child;
            foreach (var grandchild in Descendants(timeline, child.Id))
            {
                yield return grandchild;
            }
        }
    }

    /// <summary>A log line without the time Azure DevOps puts in front of it.</summary>
    private static string StripTimestamp(string line) =>
        line.Length > 29 && line[4] == '-' && line[10] == 'T' && line.IndexOf('Z') is > 18 and < 30 and var z ? line[(z + 1)..].TrimStart() : line;

    private static ExoContextInfo ContextOf(RepoRecord repo) =>
        new(repo.Id, "repo", repo.Name, repo.Root.Replace('/', Path.DirectorySeparatorChar), [new("branch", repo.DefaultBranch)]);

    private T Read<T>(Func<ReleaseState, T> read) => Session.Conversation.ReadAsync(_ => read(state), CancellationToken.None).GetAwaiter().GetResult();

    private Task<T> ChangeAsync<T>(string what, Func<ReleaseState, T> change, CancellationToken cancellationToken)
    {
        // A change saves the whole state, so a session that was taken over must stop before it overwrites the new holder's.
        CheckClaim();
        return TakenOver
            ? throw new ReleaseException("held-by-other-session", "Another session took ExoRelease over; this one changes nothing more.")
            : Session.Conversation.ChangeAsync(what, _ => change(state), cancellationToken);
    }

    private static async Task<T> Read<T>(Func<Task<T>> read)
    {
        try
        {
            return await read();
        }
        catch (AzureDevOpsException exception)
        {
            throw new ReleaseException("azure-devops", exception.Message);
        }
    }
}

/// <summary>The end of a stage's log.</summary>
public sealed record StageLog(string StageKey, string StageName, string? StepName, IReadOnlyList<string> Lines);
