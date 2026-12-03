using System.Text.RegularExpressions;
using ExoRelease.AzureDevOps;

namespace ExoRelease.Release;

/// <summary>What a stage looks like on the map; red is only ever <see cref="Failed"/>, the one state that needs the developer.</summary>
public enum StageState
{
    Passed,
    Failed,

    /// <summary>Failed, but a later run with the same change passed the same stage.</summary>
    Covered,
    Running,

    /// <summary>Waiting for a person to approve the deployment.</summary>
    Waiting,

    /// <summary>Running much longer than this stage usually takes.</summary>
    Stuck,
    NotStarted,

    /// <summary>The run ended without running the stage, for example after an earlier failure.</summary>
    NotRun,
}

/// <summary>The environments, one blue each, darker toward Prod.</summary>
public static class Environments
{
    public const string Dev = "dev";
    public const string Staging = "stg";
    public const string Prod = "prd";

    public static readonly IReadOnlyList<string> InOrder = [Dev, Staging, Prod];

    public static string Label(string environment) => environment switch
    {
        Dev => "Dev",
        Staging => "Staging",
        Prod => "Prod",
        _ => environment,
    };
}

/// <summary>A later run whose success covers this failure.</summary>
public sealed record CoveredBy(int RunId, string BuildNumber, string Commit, string Url);

/// <param name="Key">Unique across runs: the run id and the stage's identifier.</param>
/// <param name="Column">Where the stage sits left to right in its pipeline's row; parallel stages share a column.</param>
/// <param name="IsEnvironment">True for a stage that deploys to an environment, drawn large.</param>
/// <param name="Usual">How long this stage usually takes, from recent runs, when known.</param>
public sealed record StageInfo(
    string Key,
    string Id,
    string Name,
    int Order,
    int Column,
    string? Environment,
    bool IsEnvironment,
    StageState State,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    DateTimeOffset? WaitingSince,
    TimeSpan? Usual,
    IReadOnlyList<string> Approvers,
    CoveredBy? CoveredBy = null);

/// <summary>Turns a run's timeline into the stages the map shows.</summary>
public static partial class StageAnalysis
{
    /// <summary>A stage that started within this long of the one before it runs beside it.</summary>
    public static readonly TimeSpan ParallelStart = TimeSpan.FromSeconds(60);

    /// <summary>A stage counts as stuck past this many times its usual length, and never before <see cref="MinimumStuck"/>.</summary>
    public const int StuckFactor = 3;

    public static readonly TimeSpan MinimumStuck = TimeSpan.FromMinutes(15);

    /// <summary>With no history, a stage counts as stuck after an hour.</summary>
    public static readonly TimeSpan StuckWithoutHistory = TimeSpan.FromHours(1);

    public static string StageKey(int runId, string stageId) => $"{runId}/{stageId}";

    /// <param name="usual">How long each stage, by identifier, usually takes.</param>
    public static IReadOnlyList<StageInfo> Stages(
        PipelineRun run,
        IReadOnlyList<TimelineRecord> timeline,
        IReadOnlyList<PendingApproval> approvals,
        IReadOnlyDictionary<string, TimeSpan> usual,
        DateTimeOffset now)
    {
        var children = timeline.Where(r => r.ParentId is not null).ToLookup(r => r.ParentId!);
        var runApprovals = approvals.Where(a => a.RunId == run.Id).ToList();
        var stages = timeline.Where(r => r.Type == "Stage").OrderBy(r => r.Order ?? int.MaxValue).ThenBy(r => r.StartTime).ToList();

        var result = new List<StageInfo>();
        var column = -1;
        TimelineRecord? previous = null;
        foreach (var stage in stages)
        {
            column = previous is not null && RunsBeside(previous, stage) ? column : column + 1;
            previous = stage;

            var id = stage.Identifier ?? stage.Name;
            var environment = EnvironmentOf(id, stage.Name);
            var approval = WaitingApproval(stage, children);
            var waitingSince = approval?.StartTime ?? (approval is null ? null : runApprovals.FirstOrDefault()?.CreatedOn);
            var usualLength = usual.TryGetValue(id, out var length) ? length : (TimeSpan?)null;
            var state = StateOf(run, stage, approval is not null, usualLength, now);
            result.Add(new StageInfo(
                StageKey(run.Id, id),
                id,
                stage.Name,
                stage.Order ?? result.Count + 1,
                column,
                environment,
                environment is not null && DeploysTo(id, stage.Name),
                state,
                stage.StartTime,
                stage.FinishTime,
                state == StageState.Waiting ? waitingSince ?? stage.StartTime : null,
                usualLength,
                state == StageState.Waiting ? [.. runApprovals.SelectMany(a => a.Approvers).Distinct()] : []));
        }

        return result;
    }

    /// <summary>The median length of each stage that passed in <paramref name="timelines"/>.</summary>
    public static IReadOnlyDictionary<string, TimeSpan> UsualLengths(IEnumerable<IReadOnlyList<TimelineRecord>> timelines) =>
        timelines
            .SelectMany(timeline => timeline.Where(r => r.Type == "Stage" && r.Result is "succeeded" or "succeededWithIssues"
                                                         && r.StartTime is not null && r.FinishTime is not null))
            .GroupBy(r => r.Identifier ?? r.Name)
            .ToDictionary(group => group.Key, group => Median([.. group.Select(r => r.FinishTime!.Value - r.StartTime!.Value)]));

    /// <summary>The environment a stage belongs to, from words in its identifier and name; null for other stages.</summary>
    public static string? EnvironmentOf(string identifier, string name)
    {
        var words = Words(identifier, name);
        // Pre-production names hold "prod", so they are checked before Prod.
        if (words.Overlaps(["stg", "staging", "uat", "preprod", "preproduction"]) || (words.Contains("pre") && words.Overlaps(["prod", "production"])))
        {
            return Environments.Staging;
        }

        if (words.Overlaps(["prd", "prod", "production", "live"]))
        {
            return Environments.Prod;
        }

        return words.Overlaps(["dev", "development"]) ? Environments.Dev : null;
    }

    /// <summary>True when the stage deploys or releases, rather than testing or notifying in an environment.</summary>
    public static bool DeploysTo(string identifier, string name) =>
        Words(identifier, name).Overlaps(["deploy", "deployment", "release", "rollout"]);

    private static StageState StateOf(PipelineRun run, TimelineRecord stage, bool waitingApproval, TimeSpan? usual, DateTimeOffset now)
    {
        if (stage.State == "completed")
        {
            return stage.Result switch
            {
                "succeeded" or "succeededWithIssues" => StageState.Passed,
                "skipped" => StageState.NotRun,
                _ => StageState.Failed,
            };
        }

        if (waitingApproval)
        {
            return StageState.Waiting;
        }

        if (stage.State == "inProgress")
        {
            var elapsed = now - (stage.StartTime ?? now);
            var limit = usual is { } length ? Max(length * StuckFactor, MinimumStuck) : StuckWithoutHistory;
            return elapsed > limit ? StageState.Stuck : StageState.Running;
        }

        return run.Completed ? StageState.NotRun : StageState.NotStarted;
    }

    private static TimelineRecord? WaitingApproval(TimelineRecord stage, ILookup<string, TimelineRecord> children) =>
        children[stage.Id]
            .Where(child => child.Type == "Checkpoint")
            .SelectMany(checkpoint => children[checkpoint.Id])
            .FirstOrDefault(record => record.Type == "Checkpoint.Approval" && record.State is "inProgress" or "pending");

    private static bool RunsBeside(TimelineRecord previous, TimelineRecord stage) =>
        previous.StartTime is { } before && stage.StartTime is { } after
        && (after - before).Duration() <= ParallelStart
        && (previous.FinishTime is null || previous.FinishTime > after);

    private static HashSet<string> Words(string identifier, string name) =>
        [.. CamelCase().Replace(identifier, " $1").Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Concat(name.Split([' ', '_', '-', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries))
            .Select(word => word.ToLowerInvariant())];

    private static TimeSpan Median(IReadOnlyList<TimeSpan> lengths)
    {
        var sorted = lengths.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex CamelCase();
}
