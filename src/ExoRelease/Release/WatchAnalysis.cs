using System.Text.RegularExpressions;
using Exo.Platform.Conversations;
using ExoRelease.AzureDevOps;
using ExoRelease.Git;

namespace ExoRelease.Release;

/// <summary>A run with its stages, as read for a refresh.</summary>
public sealed record AnalysedRun(PipelineRun Run, IReadOnlyList<StageInfo> Stages);

/// <summary>Builds the watch view and the repo overview from runs already read; it reads nothing itself.</summary>
public static partial class WatchAnalysis
{
    /// <summary>How many later runs carrying the change the map shows per pipeline.</summary>
    public const int LaterRowsShown = 2;

    /// <summary>The pull request an Azure DevOps merge commit names, such as "Merge pull request 111456 from ..." or "Merged PR 111456: ...".</summary>
    public static int? PullRequestOf(string? mergeMessage) =>
        mergeMessage is not null && MergeMessage().Match(mergeMessage) is { Success: true } match ? int.Parse(match.Groups[1].Value) : null;

    /// <summary>The pull request of the change: the one it was watched by, else the one its merge commit names.</summary>
    public static int? PullRequestOf(WatchRecord watch) => watch.PullRequestId ?? PullRequestOf(watch.Title);

    /// <summary>The pipeline's name without the repo's name in front, such as "CICD" for "Contoso.Cargo.Inspection - CICD".</summary>
    public static string ShortName(string name, string repoName)
    {
        if (!name.StartsWith(repoName, StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        var rest = name[repoName.Length..].TrimStart(' ', '-', '_', '.', ':').Trim();
        return rest.Length == 0 ? name : rest;
    }

    /// <summary>What kind of pipeline this is, from its name; shown as a label only.</summary>
    public static string KindOf(string name)
    {
        var lower = name.ToLowerInvariant();
        if (lower.Contains("pr validation") || lower.EndsWith(" - pr", StringComparison.Ordinal) || lower.EndsWith("-pr", StringComparison.Ordinal)
            || lower.Contains(" pr ") || lower.EndsWith(" pr", StringComparison.Ordinal))
        {
            return "PR validation";
        }

        if (lower.Contains("infra"))
        {
            return "Infra";
        }

        if (lower.Contains("nightly") || lower.Contains("scheduled"))
        {
            return "Scheduled";
        }

        return "CI/CD";
    }

    /// <summary>
    /// The runs that carry the change: the pull request's newest validation run, and every run whose commit is the
    /// change or holds it. The first run of each pipeline is its row; later ones join as tinted rows.
    /// </summary>
    /// <param name="triggered">Runs of other pipelines that the repo's runs started; those a carrying run started join the change.</param>
    public static async Task<IReadOnlyList<(AnalysedRun Run, bool Later)>> RunsOfAsync(
        WatchRecord watch,
        string root,
        IReadOnlyList<AnalysedRun> runs,
        IReadOnlyList<AnalysedRun> triggered,
        IRepoGit git,
        CancellationToken cancellationToken)
    {
        var chosen = new List<(AnalysedRun, bool)>();
        var carryingIds = new HashSet<int>();
        if (PullRequestOf(watch) is { } pullRequest
            && runs.Where(r => r.Run.PullRequestId == pullRequest).MaxBy(r => r.Run.QueueTime) is { } validation)
        {
            chosen.Add((validation, false));
        }

        // Before its pull request merges, the change is only in the pull request's validation run.
        if (watch.AwaitingMerge)
        {
            return chosen;
        }

        foreach (var pipeline in runs.Where(r => r.Run.PullRequestId is null).GroupBy(r => r.Run.DefinitionId))
        {
            var carrying = new List<AnalysedRun>();
            foreach (var run in pipeline.OrderBy(r => r.Run.QueueTime))
            {
                if (run.Run.Scheduled)
                {
                    continue;
                }

                if (await git.IsAncestorAsync(root, watch.Commit, run.Run.SourceVersion, cancellationToken) == Ancestry.Yes)
                {
                    carrying.Add(run);
                }
            }

            if (carrying.Count == 0)
            {
                continue;
            }

            carryingIds.UnionWith(carrying.Select(run => run.Run.Id));
            AddPipeline(chosen, carrying);
        }

        // Later runs the map leaves out still carry the change, so the runs they started join too.
        var started = StartedBy(carryingIds, triggered.Select(r => r.Run));
        foreach (var pipeline in triggered.Where(r => started.Contains(r.Run.Id)).GroupBy(r => r.Run.DefinitionId))
        {
            AddPipeline(chosen, [.. pipeline.OrderBy(r => r.Run.QueueTime)]);
        }

        return chosen;
    }

    /// <summary>The ids of the <paramref name="candidates"/> that the runs <paramref name="from"/> started, directly or through each other.</summary>
    public static IReadOnlySet<int> StartedBy(IReadOnlySet<int> from, IEnumerable<PipelineRun> candidates)
    {
        var pending = candidates.Where(run => run.TriggeredByRunId is not null && !from.Contains(run.Id)).ToList();
        var reached = from.ToHashSet();
        var started = new HashSet<int>();
        for (var grew = true; grew;)
        {
            var next = pending.Where(run => !started.Contains(run.Id) && reached.Contains(run.TriggeredByRunId!.Value)).Select(run => run.Id).ToList();
            reached.UnionWith(next);
            started.UnionWith(next);
            grew = next.Count > 0;
        }

        return started;
    }

    /// <summary>The first run of a pipeline that carries the change is its row; the newest later ones join as tinted rows.</summary>
    private static void AddPipeline(List<(AnalysedRun, bool)> chosen, IReadOnlyList<AnalysedRun> carrying)
    {
        chosen.Add((carrying[0], false));
        chosen.AddRange(carrying.Skip(1).TakeLast(LaterRowsShown).Select(run => (run, true)));
    }

    /// <param name="repoName">Left out of the front of each pipeline's name.</param>
    public static WatchView Watch(
        WatchRecord watch,
        IReadOnlyList<(AnalysedRun Run, bool Later)> carrying,
        string repoName = "")
    {
        var rows = carrying
            .OrderByDescending(item => item.Run.Run.PullRequestId is not null)
            .ThenBy(item => item.Run.Run.DefinitionName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Run.Run.QueueTime)
            .Select(item => Row(watch, item.Run, item.Later, carrying, repoName))
            .ToList();

        var latest = rows.GroupBy(row => row.DefinitionId).Select(group => group.MaxBy(row => QueueOf(carrying, row.RunId))!).ToList();
        var (banner, strips, released) = Banner(watch, rows, latest);
        return new WatchView(
            watch.Id,
            watch.RepoId,
            watch.Commit,
            watch.Title,
            PullRequestOf(watch),
            watch.PullRequestStatus ?? (PullRequestOf(watch) is null ? null : PullRequestStates.Completed),
            watch.Stopped,
            released,
            banner,
            strips,
            rows,
            [.. watch.FollowUps.Select(FollowUpOf)]);
    }

    public static FollowUpView FollowUpOf(FollowUp followUp) =>
        new(followUp.Id, followUp.Outcome, Outcomes.Label(followUp.Outcome), followUp.Text, followUp.ChangesThings, followUp.Confirmed,
            followUp.MayRun, followUp.ProposedBy, followUp.Done, followUp.DoneNote);

    /// <summary>The overview row of one pipeline: its newest run on the default branch, else its newest run.</summary>
    public static PipelineRow Overview(PipelineDefinition definition, IReadOnlyList<AnalysedRun> runs, string defaultBranch, string? watchId, string repoName = "")
    {
        var name = ShortName(definition.Name, repoName);
        var mine = runs.Where(r => r.Run.DefinitionId == definition.Id).OrderByDescending(r => r.Run.QueueTime).ToList();
        var shown = mine.FirstOrDefault(r => r.Run.SourceBranch == $"refs/heads/{defaultBranch}") ?? mine.FirstOrDefault();
        var kind = KindOf(definition.Name);
        if (shown is null)
        {
            return new PipelineRow(definition.Id, name, kind, definition.Url, watchId is not null, watchId, null, null, null, null, null, null, [],
                ContextLevel.Done, "No runs yet");
        }

        var stages = shown.Stages.Select(stage => View(stage, null, false)).ToList();
        var (level, line) = RunStatus(shown.Run, stages);
        // A validation run belongs to whoever raised that pull request, so it never makes the repo need you.
        if (shown.Run.PullRequestId is { } pullRequest)
        {
            (level, line) = (ContextLevel.Done, $"Latest PR {pullRequest}: {line}");
        }

        return new PipelineRow(
            definition.Id,
            name,
            kind,
            definition.Url,
            watchId is not null,
            watchId,
            shown.Run.Id,
            ShortName(shown.Run.BuildNumber, repoName),
            shown.Run.Url,
            shown.Run.SourceVersion,
            shown.Run.PullRequestId is { } pr ? $"PR {pr}" : PipelineJson.ShortBranch(shown.Run.SourceBranch),
            shown.Run.QueueTime,
            stages,
            level,
            line);
    }

    /// <summary>Things that need the developer come first, then waits, then running pipelines, then the rest by name.</summary>
    public static IReadOnlyList<PipelineRow> OrderOverview(IEnumerable<PipelineRow> rows) =>
        [.. rows.OrderBy(row => (int)row.Level).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase)];

    private static MapRow Row(WatchRecord watch, AnalysedRun run, bool later, IReadOnlyList<(AnalysedRun Run, bool Later)> carrying, string repoName)
    {
        var laterRuns = carrying
            .Where(item => item.Run.Run.DefinitionId == run.Run.DefinitionId && item.Run.Run.QueueTime > run.Run.QueueTime)
            .Select(item => item.Run)
            .ToList();
        // A pull request's validation never deploys, so its plan stages stay before the merge and never count as a release.
        var validation = run.Run.PullRequestId is not null;
        var stages = run.Stages.Select(stage => validation ? stage with { Environment = null, IsEnvironment = false } : stage).Select(stage =>
        {
            CoveredBy? covered = null;
            if (stage.State == StageState.Failed && !watch.Reopened.Contains(stage.Key)
                && laterRuns.FirstOrDefault(other => other.Stages.Any(s => s.Id == stage.Id && s.State == StageState.Passed)) is { } cover)
            {
                covered = new CoveredBy(cover.Run.Id, cover.Run.BuildNumber, cover.Run.SourceVersion, cover.Run.Url);
            }

            return View(stage with { CoveredBy = covered, State = covered is null ? stage.State : StageState.Covered },
                watch.Classifications.GetValueOrDefault(stage.Key), watch.Reopened.Contains(stage.Key));
        }).ToList();

        return new MapRow(
            run.Run.Id,
            run.Run.DefinitionId,
            ShortName(run.Run.DefinitionName, repoName),
            KindOf(run.Run.DefinitionName),
            ShortName(run.Run.BuildNumber, repoName),
            run.Run.SourceVersion,
            run.Run.Url,
            later,
            run.Run.PullRequestId is not null,
            stages,
            later
                ? []
                : [.. laterRuns.Select(other => new LaterRun(
                    other.Run.Id,
                    ShortName(other.Run.BuildNumber, repoName),
                    other.Run.SourceVersion,
                    other.Run.Url,
                    RunStatus(other.Run, [.. other.Stages.Select(stage => View(stage, null, false))]).Item2))]);
    }

    private static StageView View(StageInfo stage, FailureClassification? classification, bool reopened) =>
        new(stage.Key, stage.Id, stage.Name, stage.Column, stage.Environment, stage.IsEnvironment, stage.State, stage.StartedAt, stage.FinishedAt,
            stage.WaitingSince, stage.Usual is { } usual ? (int)Math.Max(1, Math.Round(usual.TotalMinutes)) : null, stage.Approvers,
            stage.CoveredBy, classification, reopened);

    private static (StatusBanner, IReadOnlyList<AttentionStrip>, bool) Banner(
        WatchRecord watch, IReadOnlyList<MapRow> rows, IReadOnlyList<MapRow> latest)
    {
        var chips = Environments.InOrder
            .Where(env => rows.Any(row => row.Stages.Any(s => s.Environment == env && s.IsEnvironment)))
            .Select(env => new EnvironmentChip(env, EnvironmentState(latest, env)))
            .ToList();

        var failures = latest
            .SelectMany(row => row.Stages.Where(s => s.State == StageState.Failed).Select(stage => (row, stage)))
            .ToList();
        var releasePipelines = latest.Where(row => row.Stages.Any(s => s.Environment == Environments.Prod)).Select(row => row.DefinitionId).ToHashSet();
        var mainFailure = failures.FirstOrDefault(f => releasePipelines.Contains(f.row.DefinitionId));
        if (mainFailure.row is null && failures.Count > 0)
        {
            mainFailure = failures[0];
        }

        var strips = failures
            .Where(f => f.stage.Key != mainFailure.stage?.Key)
            .Select(f => new AttentionStrip($"{f.row.PipelineName} failed at {Where(f.stage)}", f.stage.Key, f.row.Url))
            .ToList();
        strips.AddRange(latest
            .SelectMany(row => row.Stages.Where(s => s.State == StageState.Stuck).Select(stage => (row, stage)))
            .Select(f => new AttentionStrip($"{f.row.PipelineName} is stuck at {f.stage.Name}", f.stage.Key, f.row.Url)));

        var released = rows.SelectMany(row => row.Stages.Select(stage => (row, stage)))
            .FirstOrDefault(item => item.stage.Environment == Environments.Prod && item.stage.IsEnvironment && item.stage.State == StageState.Passed);
        var waiting = latest.SelectMany(row => row.Stages.Where(s => s.State == StageState.Waiting).Select(stage => (row, stage))).FirstOrDefault();
        var stuck = latest.SelectMany(row => row.Stages.Where(s => s.State == StageState.Stuck).Select(stage => (row, stage))).FirstOrDefault();
        var running = latest.SelectMany(row => row.Stages.Where(s => s.State == StageState.Running).Select(stage => (row, stage))).FirstOrDefault();

        StatusBanner banner;
        if (watch.Abandoned)
        {
            banner = new StatusBanner(ContextLevel.Done, StageState.NotStarted, "The pull request was abandoned", "It will not be released.", null, chips, null);
        }
        else if (mainFailure.row is not null)
        {
            banner = new StatusBanner(ContextLevel.NeedsYou, StageState.Failed, $"Failed at {Where(mainFailure.stage)}", $"{mainFailure.row.PipelineName} · run {mainFailure.row.BuildNumber}",
                mainFailure.stage.FinishedAt, chips, new BannerAction("log", "Show failed log", StageKey: mainFailure.stage.Key));
        }
        else if (watch.AwaitingMerge)
        {
            var checking = latest.SelectMany(row => row.Stages).FirstOrDefault(s => s.State is StageState.Running or StageState.Waiting or StageState.Stuck or StageState.NotStarted);
            banner = rows.Count == 0
                ? new StatusBanner(ContextLevel.InProgress, StageState.NotStarted, "Waiting for the PR checks", "No validation run of the pull request has been seen yet.", null, chips, null)
                : checking is not null && latest.Any(row => !IsDone(row))
                    ? new StatusBanner(ContextLevel.InProgress, StageState.Running, "Running the PR checks", $"{latest[0].PipelineName} · run {latest[0].BuildNumber}", checking.StartedAt, chips, null)
                    : new StatusBanner(ContextLevel.Waiting, StageState.Waiting, "PR checks passed. Waiting for the pull request to complete",
                        "Once it completes, the watch follows its merge commit to Prod.", latest.SelectMany(r => r.Stages).Max(s => s.FinishedAt), chips, null);
        }
        else if (released.row is not null)
        {
            var via = released.row.Later
                ? $"Via a later run, {released.row.BuildNumber} for commit {Short(released.row.Commit)}, which contains your change"
                : $"{released.row.PipelineName} · run {released.row.BuildNumber}";
            var open = watch.FollowUps.Any(f => f.Outcome == Outcomes.Released && !f.Done && f.ChangesThings && !f.Confirmed);
            banner = new StatusBanner(ContextLevel.Done, StageState.Passed, "Released to Prod", via, released.stage.FinishedAt, chips,
                open ? new BannerAction("follow-ups", "Confirm follow-ups") : null);
        }
        else if (waiting.row is not null)
        {
            var target = waiting.stage.Environment is { } env ? Environments.Label(env) : waiting.stage.Name;
            var detail = waiting.stage.UsualMinutes is { } usual ? $"Usually about {usual} min" : null;
            banner = new StatusBanner(ContextLevel.Waiting, StageState.Waiting, $"Waiting for approval to deploy to {target}", detail, waiting.stage.WaitingSince, chips,
                new BannerAction("link", "Open approval in Azure DevOps", waiting.row.Url));
        }
        else if (stuck.row is not null)
        {
            banner = new StatusBanner(ContextLevel.NeedsYou, StageState.Stuck, $"Stuck at {stuck.stage.Name}",
                stuck.stage.UsualMinutes is { } usual ? $"Usually about {usual} min" : null, stuck.stage.StartedAt, chips,
                new BannerAction("link", "Open the run in Azure DevOps", stuck.row.Url));
        }
        else if (running.row is not null)
        {
            var text = running.stage.Environment is { } env && running.stage.IsEnvironment
                ? $"Deploying to {Environments.Label(env)}"
                : $"Running {running.stage.Name}";
            banner = new StatusBanner(ContextLevel.InProgress, StageState.Running, text, $"{running.row.PipelineName} · run {running.row.BuildNumber}", running.stage.StartedAt, chips, null);
        }
        else if (rows.Count == 0)
        {
            banner = new StatusBanner(ContextLevel.InProgress, StageState.NotStarted, "Waiting for pipelines to pick up the change", null, null, chips, null);
        }
        else if (latest.All(row => row.Stages.All(s => s.State is StageState.Passed or StageState.Covered or StageState.NotRun)))
        {
            banner = new StatusBanner(ContextLevel.Done, StageState.Passed, chips.Count == 0 ? "Every pipeline passed" : $"Passed to {Environments.Label(chips[^1].Environment)}",
                null, latest.SelectMany(r => r.Stages).Max(s => s.FinishedAt), chips, null);
        }
        else
        {
            banner = new StatusBanner(ContextLevel.InProgress, StageState.NotStarted, "Waiting for the next stage to start", null, null, chips, null);
        }

        return (banner, strips, released.row is not null);
    }

    private static bool IsDone(MapRow row) => row.Stages.All(s => s.State is StageState.Passed or StageState.Covered or StageState.NotRun or StageState.Failed);

    private static StageState EnvironmentState(IReadOnlyList<MapRow> latest, string environment)
    {
        var states = latest.SelectMany(row => row.Stages.Where(s => s.Environment == environment && s.IsEnvironment).Select(s => s.State)).ToList();
        StageState[] order = [StageState.Failed, StageState.Stuck, StageState.Waiting, StageState.Running, StageState.Passed, StageState.Covered, StageState.NotStarted, StageState.NotRun];
        return order.FirstOrDefault(states.Contains, StageState.NotStarted);
    }

    private static (ContextLevel, string) RunStatus(PipelineRun run, IReadOnlyList<StageView> stages)
    {
        if (stages.FirstOrDefault(s => s.State == StageState.Failed) is { } failed)
        {
            return (ContextLevel.NeedsYou, $"Failed at {Where(failed)}. Not covered.");
        }

        if (stages.FirstOrDefault(s => s.State == StageState.Stuck) is { } stuck)
        {
            return (ContextLevel.NeedsYou, $"Stuck at {stuck.Name}");
        }

        if (stages.FirstOrDefault(s => s.State == StageState.Waiting) is { } waiting)
        {
            return (ContextLevel.Waiting, $"Waiting for approval to deploy to {(waiting.Environment is { } env ? Environments.Label(env) : waiting.Name)}");
        }

        if (stages.FirstOrDefault(s => s.State == StageState.Running) is { } running)
        {
            return (ContextLevel.InProgress, $"Running {running.Name}");
        }

        return run.Result switch
        {
            "canceled" => (ContextLevel.Waiting, "Cancelled"),
            "failed" => (ContextLevel.NeedsYou, "Failed"),
            _ when !run.Completed => (ContextLevel.InProgress, "Queued"),
            _ => (ContextLevel.Done, "Passed"),
        };
    }

    private static string Where(StageView stage) =>
        stage.Environment is { } env && stage.IsEnvironment ? $"{Environments.Label(env)} ({stage.Name})" : stage.Name;

    private static DateTimeOffset QueueOf(IReadOnlyList<(AnalysedRun Run, bool Later)> carrying, int runId) =>
        carrying.First(item => item.Run.Run.Id == runId).Run.Run.QueueTime;

    public static string Short(string commit) => commit.Length > 7 ? commit[..7] : commit;

    [GeneratedRegex(@"^(?:Merge pull request|Merged PR) (\d+)\b")]
    private static partial Regex MergeMessage();
}
