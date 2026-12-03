using Microsoft.Extensions.Logging;
using ExoCode.AzureDevOps;

namespace ExoCode.Reviews;

/// <summary>Fetches a review's Azure DevOps pull request and threads, and keeps the threads on the local code.</summary>
public sealed class PullRequestSync(
    IAzureDevOpsReader reader,
    PullRequestThreadPlacer placer,
    ReviewEvents events,
    TimeProvider time,
    ILogger<PullRequestSync> logger)
{
    /// <summary>Starts a fetch in the background, or joins the one already running for the review.</summary>
    public PullRequestFetch Start(OpenReview review)
    {
        var link = review.AzureDevOps;
        lock (link)
        {
            if (link.Running is { Completed.IsCompleted: false } running)
            {
                return running;
            }

            var lookedUp = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var completed = Task.Run(() => FetchAsync(review, lookedUp));
            link.Running = new PullRequestFetch(lookedUp.Task, completed);
            return link.Running;
        }
    }

    /// <summary>Places the threads already fetched on the review's current commits; never calls Azure DevOps.</summary>
    public async Task ReplaceAsync(OpenReview review, CancellationToken cancellationToken)
    {
        var link = review.AzureDevOps;
        await link.Gate.WaitAsync(cancellationToken);
        try
        {
            var current = link.Current;
            if (current.Threads.Count == 0 || current.PlacedHead == review.Snapshot.Head)
            {
                return;
            }

            if (await PlaceAsync(review, current, current.Threads, fetchMissing: false, cancellationToken))
            {
                events.Publish(new ThreadsUpdated(review.Id, "reanchored"));
            }
        }
        finally
        {
            link.Gate.Release();
        }
    }

    // Background work: az has its own timeouts, so the fetch ends without a token.
    private async Task FetchAsync(OpenReview review, TaskCompletionSource lookedUp)
    {
        var cancellationToken = CancellationToken.None;
        var threadsChanged = false;
        try
        {
            await UpdateAsync(review, current => current with { Loading = true });
            var loading = review.AzureDevOps.Current;
            events.Publish(new AzureDevOpsUpdated(review.Id, loading.State.ToContractValue(), loading.Loading));

            var target = review.Target;
            var found = await reader.FindPullRequestAsync(target.Location.Root, target.Branch, cancellationToken);
            if (found.State != AzureDevOpsState.Ok)
            {
                threadsChanged = await FinishAsync(review, found, keepThreads: IsFailure(found.State));
                return;
            }

            await UpdateAsync(review, current => current.PullRequest?.Id == found.PullRequest!.Id
                ? current with { State = AzureDevOpsState.Ok, Message = null, PullRequest = found.PullRequest }
                : current with
                {
                    State = AzureDevOpsState.Ok,
                    Message = null,
                    PullRequest = found.PullRequest,
                    Iteration = null,
                    ThreadsLoaded = false,
                    Threads = [],
                    Placed = [],
                    PlacedHead = null,
                });
            lookedUp.TrySetResult();

            var read = await reader.ReadThreadsAsync(found, cancellationToken);
            threadsChanged = await FinishAsync(review, read, keepThreads: read.State != AzureDevOpsState.Ok);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not read the pull request of review {ReviewId}", review.Id);
            await UpdateAsync(review, current => current with
            {
                State = AzureDevOpsState.Error,
                Message = exception.Message,
                FetchedAt = Now(),
                Loading = false,
            });
        }
        finally
        {
            lookedUp.TrySetResult();
            var state = review.AzureDevOps.Current;
            events.Publish(new AzureDevOpsUpdated(review.Id, state.State.ToContractValue(), state.Loading));
            if (threadsChanged)
            {
                events.Publish(new ThreadsUpdated(review.Id, "azure-devops"));
            }
        }
    }

    /// <summary>Records a finished fetch; true when the threads shown changed.</summary>
    private async Task<bool> FinishAsync(OpenReview review, AzureDevOpsReadResult result, bool keepThreads)
    {
        var link = review.AzureDevOps;
        await link.Gate.WaitAsync(CancellationToken.None);
        try
        {
            var current = link.Current;
            var next = current with { State = result.State, Message = result.Message, FetchedAt = Now(), Loading = false };
            if (keepThreads)
            {
                link.Replace(next);
                return false;
            }

            if (result.State != AzureDevOpsState.Ok)
            {
                link.Replace(next with
                {
                    PullRequest = null,
                    Iteration = null,
                    ThreadsLoaded = result.State == AzureDevOpsState.NoPullRequest,
                    Threads = [],
                    Placed = [],
                    PlacedHead = null,
                });
                return current.Placed.Count > 0 || current.ThreadsLoaded != (result.State == AzureDevOpsState.NoPullRequest);
            }

            next = next with { PullRequest = result.PullRequest, Iteration = result.Iteration, ThreadsLoaded = true, Threads = result.Threads };
            return await PlaceAsync(review, next, result.Threads, fetchMissing: true, CancellationToken.None)
                || !current.ThreadsLoaded;
        }
        finally
        {
            link.Gate.Release();
        }
    }

    /// <summary>Places <paramref name="threads"/> and stores them on <paramref name="next"/>; call under the gate.</summary>
    private async Task<bool> PlaceAsync(
        OpenReview review,
        PullRequestSnapshot next,
        IReadOnlyList<AzureDevOpsThread> threads,
        bool fetchMissing,
        CancellationToken cancellationToken)
    {
        var snapshot = review.Snapshot;
        var placed = await placer.PlaceAsync(snapshot, threads, fetchMissing, cancellationToken);
        var previous = review.AzureDevOps.Current.Placed;
        review.AzureDevOps.Replace(next with { Placed = placed, PlacedHead = snapshot.Head });
        return !previous.SequenceEqual(placed, PlacedThreadComparer.Instance);
    }

    private async Task UpdateAsync(OpenReview review, Func<PullRequestSnapshot, PullRequestSnapshot> change)
    {
        var link = review.AzureDevOps;
        await link.Gate.WaitAsync(CancellationToken.None);
        try
        {
            link.Replace(change(link.Current));
        }
        finally
        {
            link.Gate.Release();
        }
    }

    // Failures keep what an earlier fetch showed; a missing pull request or remote clears it.
    private static bool IsFailure(AzureDevOpsState state) =>
        state is not (AzureDevOpsState.NotAzureDevOps or AzureDevOpsState.NoPullRequest);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    /// <summary>Compares what the page shows of a placed thread.</summary>
    private sealed class PlacedThreadComparer : IEqualityComparer<PlacedAdoThread>
    {
        public static readonly PlacedThreadComparer Instance = new();

        public bool Equals(PlacedAdoThread? x, PlacedAdoThread? y) =>
            x is not null && y is not null
            && x.Thread.Id == y.Thread.Id
            && x.Thread.Status == y.Thread.Status
            && x.Thread.Comments.SequenceEqual(y.Thread.Comments)
            && x.File == y.File
            && x.Side == y.Side
            && x.Outdated == y.Outdated
            && x.Position?.StartLine == y.Position?.StartLine
            && x.Position?.EndLine == y.Position?.EndLine
            && x.Anchor == y.Anchor;

        public int GetHashCode(PlacedAdoThread obj) => obj.Thread.Id;
    }
}
