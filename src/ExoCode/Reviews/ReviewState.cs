using System.Text.Json.Serialization;

namespace ExoCode.Reviews;

public enum CommentAuthor
{
    Developer,
    Agent,
}

public enum CommentState
{
    Draft,
    Sent,
}

public enum BatchKind
{
    Feedback,

    /// <summary>The developer finished the review with no comments to send.</summary>
    [JsonStringEnumMemberName("approval")]
    Finish,
}

/// <summary>The developer's verdict on someone else's pull request, given with Finish review.</summary>
public enum ReviewOutcome
{
    Approve,
    ApproveWithComments,

    /// <summary>The author has comments to answer; no approval.</summary>
    CommentsForAuthor,
}

/// <summary>What a review keeps between sessions; read and changed only under the review's lock.</summary>
public sealed class ReviewState
{
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    public string Branch { get; set; } = "";

    /// <summary>Ticked paths, each mapped to the blob it was ticked at.</summary>
    public Dictionary<string, string> Viewed { get; set; } = [];

    public List<ReviewThread> Threads { get; set; } = [];

    public List<FeedbackBatch> Batches { get; set; } = [];

    /// <summary>Done threads taken off the Conversation tab, each mapped to its last comment then; a newer comment brings it back.</summary>
    public Dictionary<string, string> Dismissed { get; set; } = [];

    /// <summary>The agent's explanations, oldest first, kept until the developer dismisses them.</summary>
    public List<AgentExplanation> Explanations { get; set; } = [];

    /// <summary>Set once the developer finished the review; sending a feedback batch clears it.</summary>
    [JsonPropertyName("approval")]
    public ReviewFinish? Finished { get; set; }

    public bool Closed { get; set; }

    /// <summary>The mode last asked for; the review shows committed code while the branch is not checked out.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReviewMode? Mode { get; set; }

    /// <summary>What the agent last saw through open_review or refresh_review.</summary>
    public AgentView? LastAgentView { get; set; }

    /// <summary>The newest commit the developer saw on the Commits tab; later commits show as new.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CommitsSeen { get; set; }

    [JsonIgnore]
    public int DraftCount => Drafts().Count;

    public static ReviewState Empty(string branch) => new() { Branch = branch };

    public IReadOnlyList<ReviewComment> Drafts() =>
        [.. Threads.SelectMany(thread => thread.Comments.Where(comment => comment.State == CommentState.Draft))];

    /// <summary>Undoes the finish, and any finish the agent has not received yet; false when there was none.</summary>
    public bool WithdrawFinish(DateTime now)
    {
        var changed = Finished is not null;
        Finished = null;
        foreach (var batch in Batches.Where(batch => batch.DeliveredAt is null))
        {
            if (batch.Kind == BatchKind.Finish)
            {
                // Marked received so a wait skips it; a finish batch carries no comments.
                batch.DeliveredAt = now;
                batch.Choices = FinishChoices.None;
                changed = true;
            }
            else if (batch.Finishes)
            {
                batch.Finishes = false;
                batch.Choices = FinishChoices.None;
                changed = true;
            }
        }

        return changed;
    }
}

public sealed class ReviewThread
{
    public const string ExoCodeSource = "exocode";

    public const string AzureDevOpsSource = "azure-devops";

    public string Id { get; set; } = "";

    public string Source { get; set; } = ExoCodeSource;

    /// <summary>
    /// Set on the local entry of an Azure DevOps thread, which holds only ExoCode comments and the local
    /// resolved flag; its position and Azure DevOps comments are never saved.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? AdoThreadId { get; set; }

    [JsonIgnore]
    public bool IsAzureDevOps => Source == AzureDevOpsSource;

    /// <summary>The file's path in the review; it follows renames.</summary>
    public string? File { get; set; }

    public ReviewSide Side { get; set; }

    /// <summary>Where the thread was written; never changes.</summary>
    public ThreadAnchor Anchor { get; set; } = new();

    /// <summary>Where the thread is now; null once outdated.</summary>
    public ThreadPosition? Position { get; set; }

    public bool Outdated { get; set; }

    public DateTime? OutdatedAt { get; set; }

    public bool Resolved { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<ReviewComment> Comments { get; set; } = [];

    public bool HasSentComment => Comments.Any(comment => comment.State == CommentState.Sent);
}

public sealed class ThreadAnchor
{
    public string Commit { get; set; } = "";

    /// <summary>The path in <see cref="Commit"/>.</summary>
    public string File { get; set; } = "";

    public int StartLine { get; set; }

    public int EndLine { get; set; }

    public string Code { get; set; } = "";

    /// <summary>True when the thread was written on uncommitted code.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WorkingTree { get; set; }
}

public sealed class ThreadPosition
{
    public string Commit { get; set; } = "";

    /// <summary>The path in <see cref="Commit"/>, which differs from the review path for the base side of a rename.</summary>
    public string File { get; set; } = "";

    public int StartLine { get; set; }

    public int EndLine { get; set; }

    /// <summary>The blob the lines are in; null when it is the blob of <see cref="File"/> in <see cref="Commit"/>, not yet looked up.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Blob { get; set; }

    /// <summary>True when <see cref="Blob"/> is uncommitted working tree content rather than the file in <see cref="Commit"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WorkingTree { get; set; }
}

public sealed class ReviewComment
{
    public string Id { get; set; } = "";

    public CommentAuthor Author { get; set; }

    public string Body { get; set; } = "";

    public CommentState State { get; set; }

    /// <summary>The branch commit when the comment was written.</summary>
    public string Commit { get; set; } = "";

    public string? BatchId { get; set; }

    /// <summary>What a thread's first comment answers when that is not a comment of the thread, such as an agent note.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReplyTo? ReplyTo { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public sealed class FeedbackBatch
{
    public string Id { get; set; } = "";

    public BatchKind Kind { get; set; }

    public DateTime CreatedAt { get; set; }

    public string Head { get; set; } = "";

    public List<string> CommentIds { get; set; } = [];

    /// <summary>True when the developer sent these comments with Finish review, so the agent ends the review after them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Finishes { get; set; }

    /// <summary>True when the developer asked, with Finish review, for the pull request to get a human review.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequestHumanReview { get; set; }

    /// <summary>True when the developer asked, with Finish review, for a pull request to be opened for the branch.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CreatePullRequest { get; set; }

    /// <summary>The developer's verdict given with Finish review; null when none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReviewOutcome? Outcome { get; set; }

    [JsonIgnore]
    public FinishChoices Choices
    {
        get => new(RequestHumanReview, CreatePullRequest, Outcome);
        set => (RequestHumanReview, CreatePullRequest, Outcome) = (value.RequestHumanReview, value.CreatePullRequest, value.Outcome);
    }

    /// <summary>When the agent received the batch; null until then.</summary>
    public DateTime? DeliveredAt { get; set; }
}

/// <param name="RequestHumanReview">True when the developer asked for the pull request to get a human review.</param>
/// <param name="CreatePullRequest">True when the developer asked for a pull request to be opened for the branch.</param>
/// <param name="Outcome">The developer's verdict on someone else's pull request; null when none.</param>
public sealed record ReviewFinish(
    DateTime At,
    string Head,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RequestHumanReview = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CreatePullRequest = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReviewOutcome? Outcome = null)
{
    [JsonIgnore]
    public FinishChoices Choices => new(RequestHumanReview, CreatePullRequest, Outcome);
}

/// <summary>What the developer asked the agent to do once the review closes; also the body of a finish request.</summary>
public sealed record FinishChoices(bool RequestHumanReview = false, bool CreatePullRequest = false, ReviewOutcome? Outcome = null)
{
    public static readonly FinishChoices None = new();

    /// <summary>False when the choices ask for more than one thing; a branch needs only one of them.</summary>
    [JsonIgnore]
    public bool IsSingle => (RequestHumanReview ? 1 : 0) + (CreatePullRequest ? 1 : 0) + (Outcome is null ? 0 : 1) <= 1;
}

public sealed class AgentExplanation
{
    public string Id { get; set; } = "";

    public string Title { get; set; } = "";

    public string Summary { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public List<ExplanationStep> Steps { get; set; } = [];
}

/// <summary>A note on lines as they were when the agent explained them; the saved lines never move.</summary>
public sealed class ExplanationStep
{
    /// <summary>The file's path in the review when the step was made.</summary>
    public string File { get; set; } = "";

    public ReviewSide Side { get; set; }

    public int StartLine { get; set; }

    public int EndLine { get; set; }

    public string Note { get; set; } = "";

    public string Code { get; set; } = "";

    /// <summary>The blob the lines were read from, working tree content included.</summary>
    public string Blob { get; set; } = "";

    /// <summary>The thread the developer's reply started; the diff then shows the thread instead of the note.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ThreadId { get; set; }
}

/// <param name="Files">Each review path mapped to its branch blob, null for a deleted file.</param>
/// <param name="OutdatedThreads">The threads that were outdated at the time.</param>
public sealed record AgentView(string Head, Dictionary<string, string?> Files, List<string> OutdatedThreads)
{
    public static AgentView Of(ReviewSnapshot snapshot, IEnumerable<ThreadView> threads) => new(
        snapshot.Head,
        snapshot.Files.ToDictionary(file => file.Path, file => file.HeadBlob),
        [.. threads.Where(thread => thread.Outdated).Select(thread => thread.Id)]);
}
