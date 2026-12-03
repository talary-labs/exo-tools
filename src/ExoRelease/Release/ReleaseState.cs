using Exo.Platform.Conversations;

namespace ExoRelease.Release;

/// <summary>The outcomes a watch has a follow-up for.</summary>
public static class Outcomes
{
    public const string Failed = "failed";
    public const string Released = "released";
    public const string WaitingForApproval = "waitingForApproval";
    public const string Stuck = "stuck";
    public const string Merged = "merged";

    public static readonly IReadOnlyList<string> All = [Merged, Failed, Released, WaitingForApproval, Stuck];

    public static string Label(string outcome) => outcome switch
    {
        Merged => "When the pull request merges",
        Failed => "When any stage fails",
        Released => "When it is released",
        WaitingForApproval => "When an approval waits",
        Stuck => "When a stage is stuck",
        _ => outcome,
    };
}

/// <summary>What the agent does when a watch reaches an outcome.</summary>
/// <param name="ChangesThings">True when doing it changes something, such as closing a task; it then waits for the developer to confirm.</param>
/// <param name="ProposedBy"><c>agent</c> or <c>developer</c>.</param>
public sealed class FollowUp
{
    public required string Id { get; init; }

    public required string Outcome { get; init; }

    public required string Text { get; set; }

    public bool ChangesThings { get; set; }

    public bool Confirmed { get; set; }

    public required string ProposedBy { get; init; }

    public bool Done { get; set; }

    public string? DoneNote { get; set; }

    /// <summary>Follow-ups that only read and report run on their own; the rest wait for the developer.</summary>
    public bool MayRun => !ChangesThings || Confirmed;
}

/// <summary>What kind of failure the agent judged a failed stage to be.</summary>
public sealed record FailureClassification(string Kind, string Note);

public static class FailureKinds
{
    public static readonly IReadOnlyList<string> All = ["ourCode", "flakyTest", "infrastructure", "externalCheck"];

    public static string Label(string kind) => kind switch
    {
        "ourCode" => "Our code",
        "flakyTest" => "Flaky test",
        "infrastructure" => "Infrastructure",
        "externalCheck" => "External check",
        _ => kind,
    };
}

/// <summary>Where a watched pull request is: <c>active</c>, <c>completed</c> or <c>abandoned</c>.</summary>
public static class PullRequestStates
{
    public const string Active = "active";
    public const string Completed = "completed";
    public const string Abandoned = "abandoned";
}

/// <summary>
/// A change being tracked until it is released: a pull request and the commit it merged, or a commit on its own. The
/// commit is empty while the pull request is still active.
/// </summary>
public sealed class WatchRecord
{
    public required string Id { get; init; }

    public required string RepoId { get; init; }

    public required string Commit { get; set; }

    public required string Title { get; set; }

    public int? PullRequestId { get; set; }

    /// <summary>One of <see cref="PullRequestStates"/>; null for a watch of a commit with no pull request.</summary>
    public string? PullRequestStatus { get; set; }

    /// <summary>True while the watched pull request has not merged, so there is no commit to follow yet.</summary>
    public bool AwaitingMerge => Commit.Length == 0;

    public bool Abandoned => PullRequestStatus == PullRequestStates.Abandoned;

    public DateTime CreatedAt { get; init; }

    public bool Stopped { get; set; }

    public List<FollowUp> FollowUps { get; init; } = [];

    /// <summary>The outcomes already told to the agent, so each is told once.</summary>
    public HashSet<string> Told { get; init; } = [];

    /// <summary>Covered failures the developer reopened because the agent got it wrong.</summary>
    public HashSet<string> Reopened { get; init; } = [];

    public Dictionary<string, FailureClassification> Classifications { get; init; } = [];
}

/// <summary>A repo the session works on.</summary>
public sealed class RepoRecord
{
    public required string Id { get; init; }

    /// <summary>The folder the repo was last opened from; any worktree of the repo serves.</summary>
    public required string Root { get; set; }

    public required string Name { get; init; }

    public required string Organization { get; init; }

    public required string Project { get; init; }

    public required string Repository { get; init; }

    public string? RepositoryId { get; set; }

    public string DefaultBranch { get; set; } = "main";

    public AzureDevOpsRepository AzureDevOps => new(Organization, Project, Repository);
}

/// <summary>Everything ExoRelease keeps on the engineer's machine, so a new session carries on with open watches.</summary>
public sealed class ReleaseState : Exo.Platform.State.IVersionedState
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<RepoRecord> Repos { get; init; } = [];

    public List<WatchRecord> Watches { get; init; } = [];

    public ConversationState Conversation { get; init; } = new();
}
