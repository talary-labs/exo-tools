using Microsoft.Extensions.DependencyInjection;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

/// <summary>
/// Two sessions on one branch. Both run in this test process, so "the other session" is a session file whose pid
/// the registry is told is a running process other than this one.
/// </summary>
public sealed class BranchTakeoverShould : IDisposable
{
    private const int OtherPid = 1;

    private readonly List<IDisposable> owned = [];

    public void Dispose()
    {
        foreach (var item in owned)
        {
            item.Dispose();
        }
    }

    [Fact]
    public async Task RefuseToOpen_WhenAnotherSessionHasTheBranchOpen()
    {
        var fixture = await FixtureAsync();
        await HandToOtherSessionAsync(fixture);
        await using var second = SecondSession();

        var refused = await Should.ThrowAsync<BranchInUseException>(
            () => second.GetRequiredService<ReviewRegistry>().OpenAsync(fixture.Repo.Root, null, null, Ct));

        refused.Message.ShouldStartWith("Branch 'feature' is open in another ExoCode session");
    }

    [Fact]
    public async Task OpenWithoutAsking_WhenTheOtherSessionEnded()
    {
        var fixture = await FixtureAsync();
        await HandToOtherSessionAsync(fixture);
        await using var second = SecondSession(otherRunning: false);

        var opened = await second.GetRequiredService<ReviewRegistry>().OpenAsync(fixture.Repo.Root, null, null, Ct);

        opened.Id.ShouldBe(fixture.Review.Id);
    }

    [Fact]
    public async Task OpenWithTheSavedThreadsAndHoldTheBranch_WhenTakingOver()
    {
        var fixture = await FixtureAsync();
        await fixture.ThreadAsync(40, 40);
        await fixture.ThreadAsync(41, 41);
        await HandToOtherSessionAsync(fixture);
        await using var second = SecondSession();
        var registry = second.GetRequiredService<ReviewRegistry>();

        var opened = await registry.OpenAsync(fixture.Repo.Root, null, null, null, takeOver: true, Ct);

        var review = registry.Find(opened.Id)!;
        using (await review.LockAsync(Ct))
        {
            review.State.Threads.Count.ShouldBe(2);
        }

        SessionFile.Read(await SessionPathAsync(fixture))!.Pid.ShouldBe(Environment.ProcessId);
    }

    [Fact]
    public async Task RefuseChangesAndLeaveTheFileAlone_OnceTheReviewWasTakenOver()
    {
        var fixture = await FixtureAsync();
        await fixture.ThreadAsync(40, 40);
        var statePath = await StatePathAsync(fixture);
        var saved = await File.ReadAllBytesAsync(statePath, Ct);
        await HandToOtherSessionAsync(fixture);

        var refused = await Should.ThrowAsync<ReviewRequestException>(() => fixture.ThreadAsync(41, 41));

        refused.Code.ShouldBe("review-taken-over");
        (await File.ReadAllBytesAsync(statePath, Ct)).ShouldBe(saved);
        fixture.Review.TakenOver.ShouldBeTrue();
    }

    [Fact]
    public async Task CloseThePageAndReleaseTheAgent_OnTheNextRefresh()
    {
        var fixture = await FixtureAsync();
        var events = fixture.Services.GetRequiredService<ReviewEvents>();
        using var subscription = events.Subscribe(fixture.Review.Id);
        var waiting = fixture.Services.GetRequiredService<FeedbackWaiter>()
            .WaitAsync(fixture.Review, TimeSpan.FromSeconds(30), null, Ct);
        await HandToOtherSessionAsync(fixture);

        await fixture.Registry.RefreshAsync(Ct);

        ReviewEvent update;
        do
        {
            update = await subscription.Reader.ReadAsync(Ct);
        }
        while (update is not ReviewClosed);

        ((ReviewClosed)update).TakenOver.ShouldBeTrue();
        var released = await Should.ThrowAsync<ReviewRequestException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(5), Ct));
        released.Code.ShouldBe("review-taken-over");
        File.Exists(await SessionPathAsync(fixture)).ShouldBeTrue();
    }

    [Fact]
    public async Task OpenAfresh_WhenATakenOverReviewIsOpenedAgain()
    {
        var fixture = await FixtureAsync(otherRunning: info => info.Pid == OtherPid && otherStillRunning);
        await HandToOtherSessionAsync(fixture);
        await fixture.Registry.RefreshAsync(Ct);
        otherStillRunning = false;

        var opened = await fixture.Registry.OpenAsync(fixture.Repo.Root, null, null, Ct);

        var review = fixture.Registry.Find(opened.Id)!;
        review.ShouldNotBeSameAs(fixture.Review);
        review.TakenOver.ShouldBeFalse();
        using (await review.LockAsync(Ct))
        {
            review.State.Closed.ShouldBeFalse();
        }
    }

    private bool otherStillRunning = true;

    private async Task<CommentFixture> FixtureAsync(Func<SessionInfo, bool>? otherRunning = null)
    {
        var fixture = await CommentFixture.CreateAsync(collection => collection.AddSingleton(
            new ReviewRegistryOptions(WatchWorkingTree: false, SessionRunning: otherRunning ?? (info => info.Pid == OtherPid))));
        owned.Add(fixture);
        return fixture;
    }

    private static ServiceProvider SecondSession(bool otherRunning = true) =>
        Services(configure: collection => collection.AddSingleton(
            new ReviewRegistryOptions(WatchWorkingTree: false, SessionRunning: info => otherRunning && info.Pid == OtherPid)));

    /// <summary>Rewrites the session file as if another process served the review, which is what a take-over leaves behind.</summary>
    private static async Task HandToOtherSessionAsync(CommentFixture fixture)
    {
        var path = await SessionPathAsync(fixture);
        SessionFile.Write(path, SessionFile.Read(path)! with { Pid = OtherPid });
    }

    private static async Task<string> SessionPathAsync(CommentFixture fixture)
    {
        var location = await fixture.Services.GetRequiredService<GitReader>().LocateAsync(fixture.Repo.Root, Ct);
        return SessionFile.PathFor(location.GitDir, "feature");
    }

    private static async Task<string> StatePathAsync(CommentFixture fixture)
    {
        var location = await fixture.Services.GetRequiredService<GitReader>().LocateAsync(fixture.Repo.Root, Ct);
        return Path.Combine(ReviewStateStore.FolderFor(location.GitDir), "feature.json");
    }
}
