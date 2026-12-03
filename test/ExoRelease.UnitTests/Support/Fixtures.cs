using ExoRelease.AzureDevOps;
using ExoRelease.Release;

namespace ExoRelease.UnitTests.Support;

/// <summary>Recorded Azure DevOps answers for Contoso.Crews.Boarding, emails and names removed.</summary>
internal static class Fixtures
{
    public static readonly AzureDevOpsRepository Boarding = new("contoso", "Contoso Engineering", "Contoso.Crews.Boarding");

    /// <summary>The run that failed at Staging Service Tests, for commit f8ac29ab.</summary>
    public const int FailedRun = 875035;

    /// <summary>A later run of the same pipeline that passed every stage up to Prod.</summary>
    public const int ReleasedRun = 884001;

    /// <summary>An App Config run waiting for approval to deploy to Production.</summary>
    public const int WaitingRun = 880277;

    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AzureDevOps", "Fixtures", name));

    public static IReadOnlyList<PipelineRun> Runs() => PipelineJson.ParseRuns(Read("builds.json"));

    public static PipelineRun Run(int id) => Runs().Single(run => run.Id == id);

    public static IReadOnlyList<TimelineRecord> Timeline(int runId) => PipelineJson.ParseTimeline(Read($"timeline-{runId}.json"));

    public static IReadOnlyList<PendingApproval> Approvals() => PipelineJson.ParseApprovals(Read("approvals.json"));

    public static AnalysedRun Analysed(int runId, DateTimeOffset? now = null) =>
        new(Run(runId), StageAnalysis.Stages(Run(runId), Timeline(runId), [], new Dictionary<string, TimeSpan>(), now ?? DateTimeOffset.UtcNow));
}
