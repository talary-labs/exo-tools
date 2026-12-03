using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using AgentPresence = Exo.Platform.Conversations.AgentPresence;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class FeedbackWaiterShould : IAsyncLifetime
{
    private static readonly TimeSpan TenMinutes = TimeSpan.FromSeconds(600);

    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 10, 15, 10, 0, 0, TimeSpan.Zero));
    private readonly ProgressLog progress = new();
    private CommentFixture fixture = null!;

    private FeedbackWaiter Waiter => fixture.Services.GetRequiredService<FeedbackWaiter>();

    private OpenReview Review => fixture.Review;

    public async ValueTask InitializeAsync() =>
        fixture = await CommentFixture.CreateAsync(services => services.AddSingleton<TimeProvider>(time));

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReturnTheBatch_WhenTheDeveloperSendsWhileTheAgentWaits()
    {
        var wait = Waiter.WaitAsync(Review, TenMinutes, progress, Ct);
        await WaitUntilAsync(() => Review.AgentWaiting);

        await fixture.ThreadAsync(1, 1, "one");
        await fixture.ThreadAsync(2, 2, "two");
        await fixture.ThreadAsync(3, 3, "three");
        await fixture.Comments.SendAsync(Review, Ct);
        var result = await wait.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        result.Status.ShouldBe("feedback");
        result.BatchId.ShouldBe("b_0001");
        result.Head.ShouldBe(Review.Snapshot.Head);
        result.Comments.ShouldNotBeNull().Select(comment => comment.Body).ShouldBe(["one", "two", "three"]);
        (await fixture.StateAsync()).Batches[0].DeliveredAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReturnFinished_WhenTheDeveloperFinishesWithoutDrafts()
    {
        var wait = Waiter.WaitAsync(Review, TenMinutes, progress, Ct);
        await WaitUntilAsync(() => Review.AgentWaiting);

        var finished = await fixture.Comments.FinishAsync(Review, FinishChoices.None, Ct);
        var result = await wait.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        result.Status.ShouldBe("finished");
        result.FinishedAt.ShouldBe(finished.FinishedAt);
        result.Head.ShouldBe(finished.Head);
    }

    [Fact]
    public async Task ReturnTheLastCommentsMarkedFinished_WhenTheDeveloperFinishesWithDrafts()
    {
        await fixture.ThreadAsync(1, 1, "last one");

        await fixture.Comments.FinishAsync(Review, FinishChoices.None, Ct);
        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("feedback");
        result.Finished.ShouldBe(true);
        result.Comments.ShouldNotBeNull().ShouldHaveSingleItem();
        (await fixture.StateAsync()).Batches.ShouldHaveSingleItem().DeliveredAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReturnPending_WhenNothingArrivesBeforeTheTimeout()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.ThreadAsync(2, 2);

        var wait = Waiter.WaitAsync(Review, TimeSpan.FromSeconds(60), progress, Ct);
        var result = await AdvanceUntilDoneAsync(wait);

        result.ShouldBe(new FeedbackResult("pending", WaitedSec: 60, OpenDrafts: 2));
        time.Advance(AgentPresence.Grace);
        Review.AgentWaiting.ShouldBeFalse();
    }

    [Fact]
    public async Task CountTheWatchCommandsCheck_AsTheAgentWaiting()
    {
        var check = Waiter.PeekAsync(Review, TimeSpan.FromSeconds(60), Ct);
        await WaitUntilAsync(() => Review.AgentWaiting);

        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(Review, Ct);
        (await check.WaitAsync(TimeSpan.FromSeconds(10), Ct)).Status.ShouldBe("feedback");

        Review.AgentWaiting.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnAWaitingBatchAtOnce()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(Review, Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("feedback");
    }

    [Fact]
    public async Task HandOverTheOlderBatchFirst()
    {
        await fixture.ThreadAsync(1, 1, "older");
        await fixture.Comments.SendAsync(Review, Ct);
        await fixture.ThreadAsync(2, 2, "newer");
        await fixture.Comments.SendAsync(Review, Ct);

        var first = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);
        var second = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        first.Comments!.ShouldHaveSingleItem().Body.ShouldBe("older");
        second.Comments!.ShouldHaveSingleItem().Body.ShouldBe("newer");
    }

    [Fact]
    public async Task HandOverEachBatchOnce()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(Review, Ct);
        await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        var again = await AdvanceUntilDoneAsync(Waiter.WaitAsync(Review, TimeSpan.FromSeconds(30), progress, Ct));

        again.Status.ShouldBe("pending");
    }

    [Fact]
    public async Task HoldBackDrafts()
    {
        await fixture.ThreadAsync(1, 1);

        var result = await AdvanceUntilDoneAsync(Waiter.WaitAsync(Review, TimeSpan.FromSeconds(30), progress, Ct));

        result.Status.ShouldBe("pending");
        result.OpenDrafts.ShouldBe(1);
    }

    [Fact]
    public async Task ReportProgressEveryFifteenSeconds()
    {
        await fixture.ThreadAsync(1, 1);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var wait = Waiter.WaitAsync(Review, TenMinutes, progress, stop.Token);
        await WaitUntilAsync(() => Review.AgentWaiting);

        for (var step = 0; step < 300 && progress.Reports.Count < 2; step++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(5, Ct);
        }

        await stop.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => wait);
        var reports = progress.Reports.ToArray();
        reports.Length.ShouldBeGreaterThanOrEqualTo(2);
        reports[0].ShouldBe(new WaitProgress(15, 600, "Waiting for the developer's review (1 draft in progress)"));
        reports[1].WaitedSec.ShouldBe(30);
    }

    [Fact]
    public async Task LeaveEveryBatchForTheNextWait_WhenTheWaitIsCancelled()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var wait = Waiter.WaitAsync(Review, TenMinutes, progress, cancel.Token);
        await WaitUntilAsync(() => Review.AgentWaiting);

        await cancel.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => wait);
        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(Review, Ct);

        (await fixture.StateAsync()).Batches.ShouldHaveSingleItem().DeliveredAt.ShouldBeNull();
        (await Waiter.WaitAsync(Review, TenMinutes, progress, Ct)).Status.ShouldBe("feedback");
    }

    [Fact]
    public async Task Fail_WhenTheReviewIsClosed()
    {
        await fixture.Registry.CloseAsync(Review, Ct);

        var exception = await Should.ThrowAsync<ReviewRequestException>(() => Waiter.WaitAsync(Review, TenMinutes, progress, Ct));

        exception.Message.ShouldBe($"Review {Review.Id} is closed. Call open_review to reopen it.");
    }

    [Fact]
    public async Task ReleaseAWaitingAgent_WhenTheReviewIsClosed()
    {
        var wait = Waiter.WaitAsync(Review, TenMinutes, progress, Ct);
        await WaitUntilAsync(() => Review.AgentWaiting);

        await fixture.Registry.CloseAsync(Review, Ct);

        await Should.ThrowAsync<ReviewRequestException>(() => wait.WaitAsync(TimeSpan.FromSeconds(10), Ct));
    }

    [Fact]
    public async Task AnnounceWhenTheAgentStartsAndStopsWaiting()
    {
        using var subscription = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);
        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(Review, Ct);

        await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        List<AgentStatus> statuses = [];
        while (subscription.Reader.TryRead(out var update))
        {
            if (update is AgentStatus status)
            {
                statuses.Add(status);
            }
        }

        statuses.ShouldBe([new AgentStatus(Review.Id, true, null), new AgentStatus(Review.Id, false, "b_0001")]);
    }

    private async Task<FeedbackResult> AdvanceUntilDoneAsync(Task<FeedbackResult> wait)
    {
        for (var step = 0; step < 2000 && !wait.IsCompleted; step++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(2, Ct);
        }

        return await wait.WaitAsync(TimeSpan.FromSeconds(10), Ct);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 500 && !condition(); attempt++)
        {
            await Task.Delay(10, Ct);
        }

        condition().ShouldBeTrue();
    }

    private sealed class ProgressLog : IProgress<WaitProgress>
    {
        public ConcurrentQueue<WaitProgress> Reports { get; } = new();

        public void Report(WaitProgress value) => Reports.Enqueue(value);
    }

    [Fact]
    public async Task ReturnFinishedWithTheHumanReviewRequest_WhenTheDeveloperAskedForOne()
    {
        await fixture.Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("finished");
        result.RequestHumanReview.ShouldBe(true);
    }

    [Fact]
    public async Task ReturnTheLastCommentsWithTheHumanReviewRequest_WhenTheDeveloperAskedForOne()
    {
        await fixture.ThreadAsync(1, 1, "last one");
        await fixture.Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("feedback");
        result.Finished.ShouldBe(true);
        result.RequestHumanReview.ShouldBe(true);
    }

    [Fact]
    public async Task ReturnFinishedWithThePullRequestRequest_WhenTheDeveloperAskedForOne()
    {
        await fixture.Comments.FinishAsync(Review, new FinishChoices(CreatePullRequest: true), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("finished");
        result.CreatePullRequest.ShouldBe(true);
        result.RequestHumanReview.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnTheLastCommentsWithThePullRequestRequest_WhenTheDeveloperAskedForOne()
    {
        await fixture.ThreadAsync(1, 1, "last one");
        await fixture.Comments.FinishAsync(Review, new FinishChoices(CreatePullRequest: true), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("feedback");
        result.Finished.ShouldBe(true);
        result.CreatePullRequest.ShouldBe(true);
    }

    [Fact]
    public async Task ReturnFinishedWithTheOutcomeAndNextSteps_WhenTheDeveloperGaveAnOutcome()
    {
        await fixture.Comments.FinishAsync(Review, new FinishChoices(Outcome: ReviewOutcome.Approve), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("finished");
        result.ReviewOutcome.ShouldBe(ReviewOutcome.Approve);
        result.NextSteps.ShouldBe(FinishNextSteps.For(new FinishChoices(Outcome: ReviewOutcome.Approve)));
        result.RequestHumanReview.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnTheLastCommentsWithTheOutcome_WhenTheDeveloperGaveOne()
    {
        await fixture.ThreadAsync(1, 1, "last one");
        await fixture.Comments.FinishAsync(Review, new FinishChoices(Outcome: ReviewOutcome.CommentsForAuthor), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.Status.ShouldBe("feedback");
        result.Finished.ShouldBe(true);
        result.ReviewOutcome.ShouldBe(ReviewOutcome.CommentsForAuthor);
        result.NextSteps.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReturnTheNextSteps_WhenTheDeveloperAskedForAHumanReview()
    {
        await fixture.Comments.FinishAsync(Review, new FinishChoices(RequestHumanReview: true), Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.NextSteps.ShouldNotBeNull().ShouldContain("a skill that tracks pull request reviews");
    }

    [Fact]
    public async Task LeaveOutTheOutcomeAndNextSteps_WhenTheDeveloperAskedForNothing()
    {
        await fixture.Comments.FinishAsync(Review, FinishChoices.None, Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        var json = System.Text.Json.JsonSerializer.Serialize(result);
        json.ShouldNotContain("ReviewOutcome");
        json.ShouldNotContain("NextSteps");
    }

    [Fact]
    public async Task LeaveOutTheHumanReviewRequest_WhenTheDeveloperDidNotAskForOne()
    {
        await fixture.Comments.FinishAsync(Review, FinishChoices.None, Ct);

        var result = await Waiter.WaitAsync(Review, TenMinutes, progress, Ct);

        result.RequestHumanReview.ShouldBeNull();
        result.CreatePullRequest.ShouldBeNull();
        var json = System.Text.Json.JsonSerializer.Serialize(result);
        json.ShouldNotContain("RequestHumanReview");
        json.ShouldNotContain("CreatePullRequest");
    }
}
