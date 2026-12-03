using Exo.Platform.Conversations;
using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

public sealed record ScopeView(
    string Environment,
    string? Service,
    string? StreamId,
    IReadOnlyList<LinkedId> RelatedIds,
    int Rung,
    string TimeLabel,
    DateTimeOffset? From,
    DateTimeOffset? To,
    KqlTarget? Target,
    string? TargetLabel,
    IReadOnlyList<string> Notes,
    string? Preflight,
    int Version,
    DateTime? ConfirmedAt,
    string? ConfirmedHow);

public sealed record EvidenceView(
    string Id,
    string Kind,
    string Title,
    string Route,
    string RouteLabel,
    string? TargetLabel,
    string? Service,
    string? Tool,
    string Environment,
    string Query,
    string? Timespan,
    string? CaseId,
    string Status,
    string? Error,
    DateTime CreatedAt,
    DateTime? AsAt,
    int RowCount,
    bool Capped,
    int RowCap,
    int? InlineOverride,
    string? DataFile,
    string? Chart,
    IReadOnlyList<string> Warnings,
    string Strength,
    string StrengthLabel,
    int? Retrieved,
    bool? ReachedEnd,
    IReadOnlyList<long> EventNumberGaps,
    long? UpToEventNumber,
    bool PersonalData,
    string? PersonalDataReason,
    string? RerunOf,
    bool Rerunnable);

/// <param name="Strength">The strongest evidence it rests on, or <c>unbacked</c> when it has none.</param>
/// <param name="Weak">Why the proof is weak, such as "log only: the pipeline drops most traces", or null.</param>
public sealed record FindingView(
    string Id,
    string Statement,
    string AuthorKind,
    string Status,
    IReadOnlyList<string> EvidenceIds,
    string? CaseId,
    string? Explanation,
    string? Anomaly,
    bool ReadyForReview,
    bool InReport,
    string Strength,
    string StrengthLabel,
    string? Weak,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CaseView(string Id, string Title, IReadOnlyList<LinkedId> Ids, string? Note, string FoundBy, bool StartedWith);

public sealed record TimelinePoint(DateTimeOffset At, string Label, string? Detail, string? EvidenceId, long? EventNumber, bool Error);

public sealed record TimelineLane(string Name, string Kind, IReadOnlyList<TimelinePoint> Points, int Hidden);

public sealed record TimelineMarker(string Id, DateTimeOffset At, string Label, string Kind, string? Lane);

/// <param name="MoreLanes">How many lanes were left out because more cannot be read side by side.</param>
public sealed record TimelineView(DateTimeOffset? From, DateTimeOffset? To, IReadOnlyList<TimelineLane> Lanes, IReadOnlyList<TimelineMarker> Markers, int MoreLanes);

public sealed record ReportView(
    IReadOnlyDictionary<string, string> Sections,
    IReadOnlyList<string> Order,
    string? Outcome,
    DateTime? FinishedAt,
    string? ReportFile);

public sealed record NextStepView(string Id, string Text, bool ChangesThings, bool Confirmed, string ProposedBy, bool Done, string? DoneNote, bool MayRun);

/// <summary>Everything the Investigation and Report tabs show of one investigation.</summary>
public sealed record InvestigationView(
    string Id,
    string Title,
    string Kind,
    string KindLabel,
    string? StartedFrom,
    string Folder,
    DateTime CreatedAt,
    int Phase,
    string? Overview,
    DateTime? OverviewAt,
    ScopeView Scope,
    IReadOnlyList<CaseView> Cases,
    IReadOnlyList<EvidenceView> Evidence,
    IReadOnlyList<FindingView> Findings,
    TimelineView Timeline,
    ReportView Report,
    IReadOnlyList<NextStepView> NextSteps,
    IReadOnlyList<SavedQueryView> SavedQueries,
    IReadOnlyList<string> Warnings,
    ContextLevel Level,
    string StatusLine);

public sealed record SavedQueryView(string Id, string Service, string Title, string Query, string Route, DateTime SavedAt);

/// <summary>An investigation as the Session tab shows it: the platform's context shape plus its counts.</summary>
public sealed record InvestigationContextView(
    string Id,
    string Kind,
    string Label,
    string Location,
    ContextLevel Level,
    string StatusLine,
    string InvestigationKind,
    string Environment,
    int Phase,
    int Cases,
    int Findings,
    int Confirmed,
    int Evidence,
    bool Finished);

/// <param name="Finished">True once the developer pressed Finish, while the agent wraps up.</param>
public sealed record SessionView(string SessionId, bool Closed, bool AgentWaiting, IReadOnlyList<InvestigationContextView> Contexts, bool Finished = false);

/// <summary>Builds what the page and the agent read from the saved investigation.</summary>
public static class InsightsViews
{
    public static readonly string[] Phases =
    [
        "Gather", "Pre-flight", "Query", "Timeline", "Anomalies", "Report", "Next steps",
    ];

    public static EvidenceView EvidenceOf(EvidenceRecord evidence) => new(
        evidence.Id,
        evidence.Kind,
        evidence.Title,
        evidence.Route,
        Routes.Label(evidence.Route),
        evidence.Target?.Describe() ?? (evidence.Service is null ? null : $"{evidence.Service} · {evidence.Tool}"),
        evidence.Service,
        evidence.Tool,
        evidence.Environment,
        evidence.Query,
        evidence.Timespan,
        evidence.CaseId,
        evidence.Status,
        evidence.Error,
        evidence.CreatedAt,
        evidence.AsAt,
        evidence.RowCount,
        evidence.Capped,
        evidence.RowCap,
        evidence.InlineOverride,
        evidence.DataFile,
        evidence.Chart,
        evidence.Warnings,
        evidence.Strength,
        Strengths.Label(evidence.Strength),
        evidence.Retrieved,
        evidence.ReachedEnd,
        evidence.EventNumberGaps,
        evidence.UpToEventNumber,
        evidence.PersonalData,
        evidence.PersonalDataReason,
        evidence.RerunOf,
        evidence.Kind == EvidenceKinds.Kql && evidence.Target is not null);

    public static FindingView FindingOf(FindingRecord finding, IReadOnlyList<EvidenceRecord> evidence)
    {
        var (strength, weak) = StrengthOf(finding, evidence);
        return new FindingView(
            finding.Id,
            finding.Statement,
            finding.AuthorKind,
            finding.Status,
            finding.EvidenceIds,
            finding.CaseId,
            finding.Explanation,
            finding.Anomaly,
            finding.ReadyForReview,
            finding.InReport,
            strength,
            strength == "unbacked" ? "unbacked" : Strengths.Label(strength),
            weak,
            finding.CreatedAt,
            finding.UpdatedAt);
    }

    /// <summary>
    /// The strongest proof a finding rests on. A finding on log lines alone is weak: the telemetry pipeline drops most
    /// traces, so a missing line proves nothing.
    /// </summary>
    public static (string Strength, string? Weak) StrengthOf(FindingRecord finding, IReadOnlyList<EvidenceRecord> evidence)
    {
        var linked = evidence.Where(e => finding.EvidenceIds.Contains(e.Id) && e.Status == EvidenceStatuses.Done).ToList();
        if (linked.Count == 0)
        {
            return ("unbacked", "No evidence is linked yet.");
        }

        if (linked.Any(e => e.Strength == Strengths.Confirmed))
        {
            return (Strengths.Confirmed, null);
        }

        if (linked.Any(e => e.Strength == Strengths.ServiceComputed))
        {
            return (Strengths.ServiceComputed, null);
        }

        return (Strengths.Claim, "Log only: the telemetry pipeline drops most traces, so a missing log line is weak proof.");
    }

    /// <summary>Warnings about the investigation as a whole, such as evidence from two environments.</summary>
    public static IReadOnlyList<string> WarningsOf(InvestigationRecord investigation)
    {
        var warnings = new List<string>();
        var environments = investigation.Evidence.Select(e => e.Environment).Distinct().ToList();
        if (environments.Count > 1)
        {
            warnings.Add($"The evidence mixes environments: {string.Join(", ", environments)}. Check each card names the one you mean.");
        }

        return warnings;
    }

    public static (ContextLevel Level, string StatusLine) StatusOf(InvestigationRecord investigation, int threadsWaitingForYou)
    {
        if (investigation.Finished)
        {
            return (ContextLevel.Done, investigation.Outcome == "inconclusive" ? "Finished: inconclusive" : "Finished: root cause found");
        }

        if (investigation.Scope.Preflight == "waiting")
        {
            return (ContextLevel.NeedsYou, "Confirm the scope before anything runs");
        }

        var ready = investigation.Findings.Count(f => f.ReadyForReview && f.Status == FindingStatuses.Open);
        if (ready > 0)
        {
            return (ContextLevel.NeedsYou, ready == 1 ? "1 finding waits for your decision" : $"{ready} findings wait for your decision");
        }

        var toConfirm = investigation.NextSteps.Count(s => s.ChangesThings && !s.Confirmed && !s.Done);
        if (toConfirm > 0)
        {
            return (ContextLevel.NeedsYou, toConfirm == 1 ? "1 next step waits for your confirm" : $"{toConfirm} next steps wait for your confirm");
        }

        if (threadsWaitingForYou > 0)
        {
            return (ContextLevel.NeedsYou, threadsWaitingForYou == 1 ? "The agent asked you something" : $"The agent asked you {threadsWaitingForYou} things");
        }

        if (investigation.Evidence.Any(e => e.Status == EvidenceStatuses.Running))
        {
            return (ContextLevel.InProgress, "Running a query");
        }

        var confirmed = investigation.Findings.Count(f => f.Status == FindingStatuses.Confirmed);
        var phase = Phases[Math.Clamp(investigation.Phase, 1, Phases.Length) - 1];
        return (ContextLevel.InProgress, $"Phase {investigation.Phase}, {phase.ToLowerInvariant()} · {investigation.Findings.Count} findings, {confirmed} confirmed");
    }

    public static ScopeView ScopeOf(Scope scope) => new(
        scope.Environment,
        scope.Service,
        scope.StreamId,
        scope.RelatedIds,
        scope.Rung,
        scope.TimeLabel,
        scope.From,
        scope.To,
        scope.Target,
        scope.Target?.Describe(),
        scope.Notes,
        scope.Preflight,
        scope.Version,
        scope.ConfirmedAt,
        scope.ConfirmedHow);

    public static NextStepView NextStepOf(NextStep step) =>
        new(step.Id, step.Text, step.ChangesThings, step.Confirmed, step.ProposedBy, step.Done, step.DoneNote, step.MayRun);

    public static SavedQueryView SavedQueryOf(SavedQuery query) => new(query.Id, query.Service, query.Title, query.Query, query.Route, query.SavedAt);
}

/// <summary>An earlier session's investigations, for the engineer to open in this session.</summary>
/// <param name="Running">True while another process still runs that session; its investigations cannot be moved then.</param>
public sealed record EarlierInvestigations(string SessionId, DateTime LastChanged, bool Running, IReadOnlyList<EarlierInvestigation> Investigations);

public sealed record EarlierInvestigation(string Id, string Title, int Phase, bool Finished);
