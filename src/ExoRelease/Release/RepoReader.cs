using System.Collections.Concurrent;
using ExoRelease.AzureDevOps;
using Microsoft.Extensions.Logging;

namespace ExoRelease.Release;

/// <summary>What was last read of a repo's pipelines.</summary>
/// <param name="Triggered">Runs of other pipelines that the repo's runs started, directly or through each other.</param>
public sealed record RepoSnapshot(
    IReadOnlyList<PipelineDefinition> Definitions,
    IReadOnlyList<AnalysedRun> Runs,
    IReadOnlyDictionary<int, IReadOnlyList<TimelineRecord>> Timelines,
    DateTimeOffset? FetchedAt,
    AzureDevOpsState State,
    string? Message,
    IReadOnlyList<AnalysedRun>? Triggered = null)
{
    public static readonly RepoSnapshot Empty = new([], [], new Dictionary<int, IReadOnlyList<TimelineRecord>>(), null, AzureDevOpsState.Ok, null);

    public IReadOnlyList<AnalysedRun> TriggeredRuns => Triggered ?? [];
}

/// <summary>Reads a repo's pipelines, runs and stages from Azure DevOps; it changes no saved state.</summary>
public sealed class RepoReader(IPipelineClient pipelines, TimeProvider time, ReleaseOptions options, ILogger logger)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<PipelineDefinition> Definitions)> definitions = new();
    private readonly ConcurrentDictionary<int, IReadOnlyList<TimelineRecord>> completedTimelines = new();

    /// <summary>How many completed runs' timelines are kept, for tests.</summary>
    internal int CachedTimelines => completedTimelines.Count;

    /// <summary>Lets go of everything kept between reads.</summary>
    public void Forget()
    {
        definitions.Clear();
        completedTimelines.Clear();
    }

    /// <summary>Reads the repo's pipelines and their newest runs, with what <paramref name="watches"/> need beyond them.</summary>
    /// <param name="watches">The repo's live watches.</param>
    /// <exception cref="AzureDevOpsException">A read the snapshot cannot do without failed.</exception>
    public async Task<RepoSnapshot> ReadAsync(RepoRecord repo, IReadOnlyList<WatchRecord> watches, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (!definitions.TryGetValue(repo.Id, out var known) || now - known.At > options.DefinitionsLifetime)
        {
            known = (now, await pipelines.GetDefinitionsAsync(repo.AzureDevOps, repo.RepositoryId!, cancellationToken));
            definitions[repo.Id] = known;
        }

        var runs = (await pipelines.GetRunsAsync(repo.AzureDevOps, [.. known.Definitions.Select(d => d.Id)], options.RunsPerPipeline, cancellationToken)).ToList();
        runs.AddRange(await WatchedPullRequestRunsAsync(repo, known.Definitions, runs, watches, cancellationToken));
        var triggered = await TriggeredRunsAsync(repo, runs, watches, cancellationToken);
        var approvals = runs.Concat(triggered).Any(r => !r.Completed) ? await PendingApprovalsAsync(repo, cancellationToken) : [];
        var timelines = new Dictionary<int, IReadOnlyList<TimelineRecord>>();
        foreach (var run in runs.Concat(triggered))
        {
            if (!completedTimelines.TryGetValue(run.Id, out var timeline))
            {
                timeline = await pipelines.GetTimelineAsync(repo.AzureDevOps, run.Id, cancellationToken);
                if (run.Completed)
                {
                    completedTimelines[run.Id] = timeline;
                }
            }

            timelines[run.Id] = timeline;
        }

        // Timelines of runs this read no longer returns are not shown anywhere, so they are let go.
        foreach (var stale in completedTimelines.Keys.Where(id => !timelines.ContainsKey(id)).ToList())
        {
            completedTimelines.TryRemove(stale, out _);
        }

        List<AnalysedRun> Analyse(IEnumerable<PipelineRun> read) => read.GroupBy(r => r.DefinitionId).SelectMany(pipeline =>
        {
            var usual = StageAnalysis.UsualLengths(pipeline.Where(r => r.Completed).Select(r => timelines[r.Id]));
            return pipeline.Select(run => new AnalysedRun(run, StageAnalysis.Stages(run, timelines[run.Id], approvals, usual, now)));
        }).ToList();
        return new RepoSnapshot(known.Definitions, Analyse(runs), timelines, now, AzureDevOpsState.Ok, null, Analyse(triggered));
    }

    /// <summary>The validation runs of each watched pull request that the newest runs of its pipeline left out.</summary>
    private async Task<IReadOnlyList<PipelineRun>> WatchedPullRequestRunsAsync(
        RepoRecord repo, IReadOnlyList<PipelineDefinition> known, IReadOnlyList<PipelineRun> runs, IReadOnlyList<WatchRecord> watches, CancellationToken cancellationToken)
    {
        var missing = watches
            .Select(WatchAnalysis.PullRequestOf)
            .OfType<int>()
            .Distinct()
            .Where(pullRequest => !runs.Any(r => r.PullRequestId == pullRequest))
            .ToList();
        var validation = known.Where(d => WatchAnalysis.KindOf(d.Name) == "PR validation").Select(d => d.Id).ToList();
        List<PipelineRun> found = [];
        foreach (var pullRequest in missing)
        {
            found.AddRange((await pipelines.GetPullRequestRunsAsync(repo.AzureDevOps, validation.Count > 0 ? validation : [.. known.Select(d => d.Id)], pullRequest, cancellationToken))
                .Where(run => runs.All(r => r.Id != run.Id) && found.All(r => r.Id != run.Id)));
        }

        return found;
    }

    /// <summary>
    /// The runs of other pipelines in the project that the repo's runs started, directly or through each other. Read
    /// only while a merged change is watched, since only then can they carry it.
    /// </summary>
    private async Task<IReadOnlyList<PipelineRun>> TriggeredRunsAsync(
        RepoRecord repo, IReadOnlyList<PipelineRun> runs, IReadOnlyList<WatchRecord> watches, CancellationToken cancellationToken)
    {
        var merged = watches.Where(w => !w.AwaitingMerge).Select(w => w.Commit).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (runs.Count == 0 || merged.Count == 0)
        {
            return [];
        }

        // From the first run of a watched merge commit, so a pipeline that rarely runs does not reach back weeks.
        var since = runs.Where(r => merged.Contains(r.SourceVersion)).Select(r => r.QueueTime).DefaultIfEmpty(runs.Min(r => r.QueueTime)).Min();
        IReadOnlyList<PipelineRun> project;
        try
        {
            project = await pipelines.GetTriggeredRunsAsync(repo.AzureDevOps, since, cancellationToken);
        }
        catch (AzureDevOpsException exception)
        {
            // The repo's own runs still show the change; only the pipelines they started are missing.
            logger.LogInformation("Could not read the runs that the runs of {Repo} started: {Message}", repo.Name, exception.Message);
            return [];
        }

        if (project.Count >= PipelineClient.TriggeredRunsRead)
        {
            logger.LogInformation("The project started {Count} runs since {Since}; older runs that {Repo} started may be missing", project.Count, since, repo.Name);
        }

        var started = WatchAnalysis.StartedBy(runs.Select(r => r.Id).ToHashSet(), project);
        return [.. project.Where(r => started.Contains(r.Id))];
    }

    private async Task<IReadOnlyList<PendingApproval>> PendingApprovalsAsync(RepoRecord repo, CancellationToken cancellationToken)
    {
        try
        {
            return await pipelines.GetPendingApprovalsAsync(repo.AzureDevOps, cancellationToken);
        }
        catch (AzureDevOpsException exception)
        {
            // Approvers are a detail of a waiting stage; the stage still shows as waiting without them.
            logger.LogInformation("Could not read pending approvals of {Repo}: {Message}", repo.Name, exception.Message);
            return [];
        }
    }
}
