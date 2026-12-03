using Exo.Platform.Conversations;
using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

/// <summary>The kinds of investigation, each with its own starting layout.</summary>
public static class InvestigationKinds
{
    public const string SystemWide = "systemWide";
    public const string IndividualCase = "individualCase";
    public const string Traffic = "traffic";

    public static readonly IReadOnlyList<string> All = [SystemWide, IndividualCase, Traffic];

    public static string Label(string kind) => kind switch
    {
        SystemWide => "System-wide issue",
        IndividualCase => "Individual case",
        Traffic => "Traffic analysis",
        _ => kind,
    };
}

public static class FindingStatuses
{
    public const string Open = "open";
    public const string Confirmed = "confirmed";
    public const string Rejected = "rejected";
    public const string Inconclusive = "inconclusive";

    public static readonly IReadOnlyList<string> All = [Open, Confirmed, Rejected, Inconclusive];
}

/// <summary>How strong a piece of evidence is: a log line is a claim, the event stream is truth.</summary>
public static class Strengths
{
    public const string Claim = "claim";
    public const string Confirmed = "confirmed";
    public const string ServiceComputed = "serviceComputed";

    public static string Label(string strength) => strength switch
    {
        Claim => "log only",
        Confirmed => "in the stream",
        ServiceComputed => "from the service",
        _ => strength,
    };
}

public static class EvidenceKinds
{
    /// <summary>A KQL query ExoInvestigate ran.</summary>
    public const string Kql = "kql";

    /// <summary>An event stream the agent read through a service MCP.</summary>
    public const string Stream = "stream";

    /// <summary>An aggregate's state the agent read with <c>get_state</c>, quoted as the service computed it.</summary>
    public const string State = "state";

    /// <summary>Any other service MCP result the agent sent.</summary>
    public const string Mcp = "mcp";

    public static readonly IReadOnlyList<string> FromAgent = [Stream, State, Mcp];

    public static string StrengthOf(string kind) => kind switch
    {
        Kql => Strengths.Claim,
        Stream => Strengths.Confirmed,
        _ => Strengths.ServiceComputed,
    };
}

public static class EvidenceStatuses
{
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "failed";

    /// <summary>The store said too many requests; the read stopped and was not retried.</summary>
    public const string Stopped = "stopped";
}

/// <summary>The rungs of the widening ladder: 24 hours, then 7 days, then the engineer chooses.</summary>
public static class Rungs
{
    public static string Label(int rung) => rung switch
    {
        1 => "Last 24 h",
        2 => "Last 7 days",
        _ => "Wider, chosen by you",
    };

    public static TimeSpan? Range(int rung) => rung switch
    {
        1 => TimeSpan.FromHours(24),
        2 => TimeSpan.FromDays(7),
        _ => null,
    };
}

public sealed class LinkedId
{
    public required string Name { get; init; }

    public required string Value { get; init; }
}

/// <summary>What an investigation reads: the environment, the service, the IDs and the time, confirmed before anything runs.</summary>
public sealed class Scope
{
    public string Environment { get; set; } = "prd";

    public string? Service { get; set; }

    public string? StreamId { get; set; }

    public List<LinkedId> RelatedIds { get; set; } = [];

    /// <summary>1 for 24 hours, 2 for 7 days, 3 for a range the engineer chose in <see cref="From"/> and <see cref="To"/>.</summary>
    public int Rung { get; set; } = 1;

    public DateTimeOffset? From { get; set; }

    public DateTimeOffset? To { get; set; }

    /// <summary>Where the queries go first, such as the environment's Log Analytics workspace.</summary>
    public KqlTarget? Target { get; set; }

    /// <summary>Anything else the engineer should check before confirming, one line each.</summary>
    public List<string> Notes { get; set; } = [];

    /// <summary>Null until the agent states the scope; then <c>waiting</c> until the engineer confirms it.</summary>
    public string? Preflight { get; set; }

    /// <summary>Goes up each time the agent states the scope, so a confirm names the scope it was given for.</summary>
    public int Version { get; set; }

    public DateTime? ConfirmedAt { get; set; }

    /// <summary><c>page</c>, or the engineer's own words when they confirmed in the chat.</summary>
    public string? ConfirmedHow { get; set; }

    public bool Confirmed => Preflight == "confirmed";

    public string TimeLabel => Rung >= 3 && From is { } from
        ? $"{from.UtcDateTime:yyyy-MM-dd HH:mm} to {(To is { } to ? to.UtcDateTime.ToString("yyyy-MM-dd HH:mm") : "now")} UTC"
        : Rungs.Label(Rung);
}

/// <summary>One crew member, booking or account the investigation looks at, with the IDs that reach it.</summary>
public sealed class CaseRecord
{
    public required string Id { get; init; }

    public required string Title { get; set; }

    public List<LinkedId> Ids { get; set; } = [];

    public string? Note { get; set; }

    public required string FoundBy { get; init; }

    /// <summary>True for the case the investigation started from.</summary>
    public bool StartedWith { get; set; }
}

/// <summary>One piece of proof: a query and its saved rows, or a service MCP result the agent sent.</summary>
public sealed class EvidenceRecord
{
    public required string Id { get; init; }

    public required string Kind { get; init; }

    public required string Title { get; set; }

    /// <summary>A KQL route, or <c>mcpGateway</c>.</summary>
    public required string Route { get; init; }

    public KqlTarget? Target { get; init; }

    /// <summary>For MCP evidence: the service and tool, such as <c>cargo-prelaunchclearance</c> and <c>get_state</c>.</summary>
    public string? Service { get; init; }

    public string? Tool { get; init; }

    public string? Arguments { get; init; }

    /// <summary>The environment the evidence came from: <c>prd</c>, <c>stg</c> or <c>dev</c>.</summary>
    public required string Environment { get; init; }

    /// <summary>The KQL as written, or the tool call as text.</summary>
    public required string Query { get; init; }

    public string? Timespan { get; set; }

    public string? CaseId { get; set; }

    public required string Status { get; set; }

    public string? Error { get; set; }

    public DateTime CreatedAt { get; init; }

    /// <summary>When the result was read, so a record that can change later is quoted as at that time.</summary>
    public DateTime? AsAt { get; set; }

    public int RowCount { get; set; }

    public bool Capped { get; set; }

    public int RowCap { get; set; }

    /// <summary>How many rows went to the agent in full, when it asked for more than the usual limit.</summary>
    public int? InlineOverride { get; set; }

    public string? DataFile { get; set; }

    public string? Chart { get; set; }

    public bool Ordered { get; set; }

    public List<string> Warnings { get; set; } = [];

    /// <summary>For a stream read: how many events came back and whether an empty page ended the read.</summary>
    public int? Retrieved { get; set; }

    public bool? ReachedEnd { get; set; }

    public List<long> EventNumberGaps { get; set; } = [];

    /// <summary>For a state read: the event the state was replayed up to.</summary>
    public long? UpToEventNumber { get; set; }

    /// <summary>True when the agent asked the service for personal data, which the service audit-logs.</summary>
    public bool PersonalData { get; set; }

    public string? PersonalDataReason { get; set; }

    /// <summary>The evidence this one reran, when the engineer or the agent ran a query again.</summary>
    public string? RerunOf { get; init; }

    public string Strength => EvidenceKinds.StrengthOf(Kind);
}

/// <summary>One statement with its proof. Only the engineer confirms it.</summary>
public sealed class FindingRecord
{
    public required string Id { get; init; }

    public required string Statement { get; set; }

    public required string AuthorKind { get; init; }

    public string Status { get; set; } = FindingStatuses.Open;

    /// <summary>Who set the status last; once the engineer did, the agent cannot change it.</summary>
    public string StatusBy { get; set; } = AuthorKinds.Agent;

    public List<string> EvidenceIds { get; set; } = [];

    public string? CaseId { get; set; }

    /// <summary>The agent's explanation: what the evidence shows and why it matters.</summary>
    public string? Explanation { get; set; }

    /// <summary>The anomaly it names, such as <c>missing event</c> or <c>time gap</c>.</summary>
    public string? Anomaly { get; set; }

    /// <summary>True when the agent thinks the evidence is enough and asks the engineer to decide.</summary>
    public bool ReadyForReview { get; set; }

    public bool InReport { get; set; }

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; set; }
}

/// <summary>A point the agent or the engineer put on the timeline, such as the dead-lettered message.</summary>
public sealed class TimelineEventRecord
{
    public required string Id { get; init; }

    public DateTimeOffset At { get; init; }

    public required string Lane { get; init; }

    public required string Label { get; init; }

    /// <summary><c>deadLetter</c>, <c>deploy</c> or <c>note</c>.</summary>
    public required string Kind { get; init; }

    public string? EvidenceId { get; init; }
}

/// <summary>A next step after the investigation, such as updating the work item; one that changes things waits for the engineer.</summary>
public sealed class NextStep
{
    public required string Id { get; init; }

    public required string Text { get; set; }

    public bool ChangesThings { get; init; }

    public bool Confirmed { get; set; }

    public required string ProposedBy { get; init; }

    public bool Done { get; set; }

    public string? DoneNote { get; set; }

    public bool MayRun => !ChangesThings || Confirmed;
}

/// <summary>One investigation: a context of the session, with its own folder for saved rows and the report.</summary>
public sealed class InvestigationRecord
{
    public required string Id { get; init; }

    public required string Title { get; set; }

    public required string Kind { get; init; }

    /// <summary>Where it started, such as a support request or an alert.</summary>
    public string? StartedFrom { get; set; }

    public required string Folder { get; init; }

    public DateTime CreatedAt { get; init; }

    public Scope Scope { get; init; } = new();

    /// <summary>The phase of the investigation skill the agent is in, 1 to 7.</summary>
    public int Phase { get; set; } = 1;

    /// <summary>"Where we are": the agent's short account of the investigation so far.</summary>
    public string? Overview { get; set; }

    public DateTime? OverviewAt { get; set; }

    public List<CaseRecord> Cases { get; init; } = [];

    public List<EvidenceRecord> Evidence { get; init; } = [];

    public List<FindingRecord> Findings { get; init; } = [];

    public List<TimelineEventRecord> TimelineEvents { get; init; } = [];

    /// <summary>The report's written sections by name: summary, rootCause, impact, resolution.</summary>
    public Dictionary<string, string> ReportSections { get; init; } = [];

    /// <summary>The findings in the report, in the order the story reads.</summary>
    public List<string> ReportOrder { get; init; } = [];

    public List<NextStep> NextSteps { get; init; } = [];

    /// <summary>Null while open; <c>resolved</c> or <c>inconclusive</c> once finished.</summary>
    public string? Outcome { get; set; }

    public DateTime? FinishedAt { get; set; }

    public string? ReportFile { get; set; }

    public bool Finished => Outcome is not null;
}

/// <summary>A query that helped once, offered first in the next investigation of its service.</summary>
public sealed class SavedQuery
{
    public required string Id { get; init; }

    public required string Service { get; init; }

    public required string Title { get; init; }

    public required string Query { get; init; }

    public required string Route { get; init; }

    public DateTime SavedAt { get; init; }
}

public sealed class InsightsState : IVersionedState
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<InvestigationRecord> Investigations { get; init; } = [];

    public List<SavedQuery> SavedQueries { get; init; } = [];

    public ConversationState Conversation { get; init; } = new();
}
