using System.Text.Json.Serialization;
using Exo.Platform.Conversations;

namespace ExoCode.Reviews;

/// <summary>
/// What a wait for feedback returned: <c>feedback</c> with a batch of comments, <c>finished</c>, or <c>pending</c>
/// when the time ran out. Fields that do not belong to the status are left out.
/// </summary>
/// <param name="Finished">True on feedback the developer sent with Finish review: the agent ends the review after it.</param>
/// <param name="RequestHumanReview">True when the developer finished and asked for the pull request to get a human review.</param>
/// <param name="CreatePullRequest">True when the developer finished and asked for a pull request to be opened for the branch.</param>
/// <param name="ReviewOutcome">The developer's verdict on someone else's pull request, given with the finish.</param>
/// <param name="NextSteps">What the agent does after close_review for what the developer asked with the finish.</param>
public sealed record FeedbackResult(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BatchId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? SentAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? FinishedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Head = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FeedbackComment>? Comments = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? WaitedSec = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? OpenDrafts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Finished = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? RequestHumanReview = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? CreatePullRequest = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReviewOutcome? ReviewOutcome = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextSteps = null);

/// <summary>What is waiting for the agent: <c>feedback</c> with its batch, <c>finished</c>, or <c>none</c>.</summary>
public sealed record PendingFeedback(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BatchId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CommentCount = null);

/// <summary>How long a wait has lasted, reported while it goes on.</summary>
public sealed record WaitProgress(int WaitedSec, int TimeoutSec, string Message);

/// <summary>Hands feedback batches to the agent, oldest first and each exactly once.</summary>
public sealed class FeedbackWaiter(ReviewEvents events, TimeProvider time)
{
    public static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Returns the oldest batch the agent has not received, waiting up to <paramref name="timeout"/> for one.
    /// A batch counts as received only when it is returned, so a cancelled wait leaves every batch for the next one.
    /// </summary>
    public async Task<FeedbackResult> WaitAsync(
        OpenReview review, TimeSpan timeout, IProgress<WaitProgress>? progress, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        using (await review.LockAsync(cancellationToken))
        {
            EnsureOpen(review);
            review.LastDeliveredBatchId = LastDelivered(review.State);
        }

        using var visit = Presence(review).Enter();
        while (true)
        {
            Task signal;
            int drafts;
            using (await review.LockAsync(cancellationToken))
            {
                EnsureOpen(review);
                cancellationToken.ThrowIfCancellationRequested();

                var state = review.State;
                if (state.Batches.FirstOrDefault(batch => batch.DeliveredAt is null) is { } batch)
                {
                    batch.DeliveredAt = time.GetUtcNow().UtcDateTime;
                    review.Save();
                    review.LastDeliveredBatchId = batch.Id;
                    visit.TookWork();
                    var requestHumanReview = batch.RequestHumanReview ? true : (bool?)null;
                    var createPullRequest = batch.CreatePullRequest ? true : (bool?)null;
                    var nextSteps = FinishNextSteps.For(batch.Choices);
                    return batch.Kind == BatchKind.Finish
                        ? new FeedbackResult(
                            "finished",
                            FinishedAt: batch.CreatedAt,
                            Head: batch.Head,
                            RequestHumanReview: requestHumanReview,
                            CreatePullRequest: createPullRequest,
                            ReviewOutcome: batch.Outcome,
                            NextSteps: nextSteps)
                        : new FeedbackResult(
                            "feedback",
                            BatchId: batch.Id,
                            SentAt: batch.CreatedAt,
                            Head: batch.Head,
                            Comments: FeedbackComments.Of(state, batch, review.AzureDevOps.Current),
                            Finished: batch.Finishes ? true : null,
                            RequestHumanReview: requestHumanReview,
                            CreatePullRequest: createPullRequest,
                            ReviewOutcome: batch.Finishes ? batch.Outcome : null,
                            NextSteps: batch.Finishes ? nextSteps : null);
                }

                signal = review.FeedbackSignal;
                drafts = state.DraftCount;
            }

            var elapsed = time.GetElapsedTime(started);
            if (elapsed >= timeout)
            {
                return new FeedbackResult("pending", WaitedSec: (int)timeout.TotalSeconds, OpenDrafts: drafts);
            }

            var untilTick = ProgressInterval - TimeSpan.FromTicks(elapsed.Ticks % ProgressInterval.Ticks);
            using var delayEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var delay = Task.Delay(untilTick < timeout - elapsed ? untilTick : timeout - elapsed, time, delayEnded.Token);
            var first = await Task.WhenAny(signal, delay);
            await delayEnded.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();

            elapsed = time.GetElapsedTime(started);
            if (first == delay && elapsed < timeout)
            {
                progress?.Report(new WaitProgress(
                    (int)elapsed.TotalSeconds,
                    (int)timeout.TotalSeconds,
                    $"Waiting for the developer's review ({drafts} {(drafts == 1 ? "draft" : "drafts")} in progress)"));
            }
        }
    }

    /// <summary>
    /// Says whether a batch is waiting for the agent, waiting up to <paramref name="timeout"/> for one, without handing
    /// it over: the batch stays for <see cref="WaitAsync"/>.
    /// </summary>
    public async Task<PendingFeedback> PeekAsync(OpenReview review, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        using (await review.LockAsync(cancellationToken))
        {
            review.LastDeliveredBatchId = LastDelivered(review.State);
        }

        using var visit = Presence(review).Enter();
        while (true)
        {
            Task signal;
            using (await review.LockAsync(cancellationToken))
            {
                EnsureOpen(review);
                if (review.State.Batches.FirstOrDefault(batch => batch.DeliveredAt is null) is { } batch)
                {
                    return batch.Kind == BatchKind.Finish
                        ? new PendingFeedback("finished")
                        : new PendingFeedback("feedback", batch.Id, batch.CommentIds.Count);
                }

                signal = review.FeedbackSignal;
            }

            var remaining = timeout - time.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
            {
                return new PendingFeedback("none");
            }

            using var delayEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await Task.WhenAny(signal, Task.Delay(remaining, time, delayEnded.Token));
            await delayEnded.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private AgentPresence Presence(OpenReview review) =>
        review.Presence(() => new AgentPresence(time, () => events.Publish(new AgentStatus(review.Id, review.AgentWaiting, review.LastDeliveredBatchId))));

    private static string? LastDelivered(ReviewState state) =>
        state.Batches.LastOrDefault(batch => batch.DeliveredAt is not null)?.Id;

    private static void EnsureOpen(OpenReview review)
    {
        if (review.State.Closed)
        {
            throw ReviewRequestException.NotOpen(review);
        }
    }
}
