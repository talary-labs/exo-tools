using ExoCode.AzureDevOps;

namespace ExoCode.Reviews;

/// <summary>An Azure DevOps thread placed on the review's local code.</summary>
/// <param name="File">The review path; the reported path when outdated, null for a thread on the pull request.</param>
/// <param name="Side">Null for a thread without lines.</param>
/// <param name="Position">Where the thread is now; null when outdated or without lines.</param>
/// <param name="Anchor">The reported lines; its code is null when the reported commit or file is missing locally.</param>
public sealed record PlacedAdoThread(
    AzureDevOpsThread Thread,
    string? File,
    ReviewSide? Side,
    ThreadPosition? Position,
    AnchorView? Anchor,
    bool Outdated)
{
    /// <summary>True for threads listed in the Pull Request tab: without lines, or outdated.</summary>
    public bool Overview => Side is null || Outdated;
}

/// <summary>What the last Azure DevOps fetch of a review found, kept in memory only.</summary>
/// <param name="ThreadsLoaded">False until threads were read for <see cref="PullRequest"/>.</param>
/// <param name="PlacedHead">The branch tip <see cref="Placed"/> was computed for.</param>
public sealed record PullRequestSnapshot(
    AzureDevOpsState State,
    string? Message,
    DateTime? FetchedAt,
    bool Loading,
    AzureDevOpsPullRequest? PullRequest,
    AzureDevOpsIteration? Iteration,
    bool ThreadsLoaded,
    IReadOnlyList<AzureDevOpsThread> Threads,
    IReadOnlyList<PlacedAdoThread> Placed,
    string? PlacedHead)
{
    public static readonly PullRequestSnapshot None =
        new(AzureDevOpsState.NotAzureDevOps, null, null, false, null, null, false, [], [], null);

    public PlacedAdoThread? Find(int adoThreadId) => Placed.FirstOrDefault(placed => placed.Thread.Id == adoThreadId);

    /// <summary>The Azure DevOps address of a discussion in the pull request, null without one.</summary>
    public string? DiscussionUrl(int adoThreadId) =>
        Find(adoThreadId)?.Thread.Url ?? (PullRequest is { } pullRequest ? $"{pullRequest.Url}?discussionId={adoThreadId}" : null);
}

/// <summary>A started Azure DevOps fetch: <see cref="LookedUp"/> ends once the pull request is known.</summary>
public sealed record PullRequestFetch(Task LookedUp, Task Completed);

/// <summary>A review's Azure DevOps snapshot and the fetch running for it.</summary>
public sealed class PullRequestLink
{
    private volatile PullRequestSnapshot current = PullRequestSnapshot.None;

    public PullRequestSnapshot Current => current;

    /// <summary>Serialises placing threads and replacing <see cref="Current"/>.</summary>
    internal SemaphoreSlim Gate { get; } = new(1, 1);

    /// <summary>Guarded by locking this link.</summary>
    internal PullRequestFetch? Running { get; set; }

    internal void Replace(PullRequestSnapshot next) => current = next;
}
