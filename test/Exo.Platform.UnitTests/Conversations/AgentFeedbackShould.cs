using Exo.Platform.Conversations;

namespace Exo.Platform.UnitTests.Conversations;

public sealed class AgentFeedbackShould
{
    private readonly ConversationTestKit kit = new();

    private AgentFeedback Feedback => new(kit.Time);

    [Fact]
    public async Task ReturnSentCommentsGroupedByContext_WithTheContextHeader()
    {
        var other = new ExoContextInfo("repo-2", "repo", "cargo-infra", @"C:\src\cargo-infra", []);
        kit.Session.AddContext(other);
        await kit.StartAsync();
        await kit.StartAsync("And Prod?");
        await kit.Conversation.StartThreadAsync(other.Id, "stage", "run/2/stage/Deploy_Dev", new AnchorSnapshot("Deploy to Dev"), "Infra?", "You", TestContext.Current.CancellationToken);
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);

        var result = await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken);

        result.Status.ShouldBe("feedback");
        result.Summary.ShouldBe("2 comments on cargo-api, 1 comment on cargo-infra");
        result.Groups!.Single(g => g.ContextId == "repo-1").Comments[0].Header
            .ShouldBe(@"repo: cargo-api · path: C:\src\cargo-api · branch: main · stage: Deploy to Prod (CI/CD · run 7)");
    }

    [Fact]
    public async Task HandEachBatchOverOnce()
    {
        await kit.StartAsync();
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);
        await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken);

        var second = Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(30), null, TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        kit.Time.Advance(TimeSpan.FromSeconds(31));

        (await second.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).Status.ShouldBe("pending");
    }

    [Fact]
    public async Task ReturnNoticesTheToolSent_WithoutTheDeveloperWriting()
    {
        await kit.Conversation.NotifyAgentAsync("repo-1", "stage-failed", "Deploy to Dev failed", "Read the log.", TestContext.Current.CancellationToken);

        var result = await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken);

        result.Groups!.Single().Notices.Single().Title.ShouldBe("Deploy to Dev failed");
    }

    [Fact]
    public async Task HoldBackNotices_AboutAContextTheAgentHasNotOpened()
    {
        kit.Session.LimitNoticesToAgentContexts();
        await kit.Conversation.NotifyAgentAsync("repo-1", "stage-failed", "Deploy to Dev failed", "Read the log.", TestContext.Current.CancellationToken);
        var before = await Feedback.PeekAsync(kit.Session, TimeSpan.Zero, TestContext.Current.CancellationToken);

        kit.Session.AgentUses("repo-1");
        var result = await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken);

        before.Status.ShouldBe("none");
        result.Groups!.Single().Notices.Single().Title.ShouldBe("Deploy to Dev failed");
    }

    [Fact]
    public void KnowWhichContextsTheAgentOpened_WhetherOrNotNoticesAreLimited()
    {
        kit.Session.AgentUses("repo-1");

        kit.Session.AgentOpened("repo-1").ShouldBeTrue();
        kit.Session.AgentOpened("repo-2").ShouldBeFalse();
        kit.Session.NoticesReachAgent("repo-2").ShouldBeTrue();
    }

    [Fact]
    public async Task TellTheAgentOnce_WhenTheDeveloperFinishes()
    {
        var ended = false;
        kit.Session.OnFinish = _ =>
        {
            ended = true;
            return Task.CompletedTask;
        };
        await kit.Session.FinishAsync(TestContext.Current.CancellationToken);

        var peek = await Feedback.PeekAsync(kit.Session, TimeSpan.Zero, TestContext.Current.CancellationToken);
        var first = await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken);
        var after = await Feedback.PeekAsync(kit.Session, TimeSpan.Zero, TestContext.Current.CancellationToken);

        ended.ShouldBeTrue();
        peek.Status.ShouldBe("finished");
        first.Status.ShouldBe("finished");
        after.Status.ShouldBe("none");
    }

    [Fact]
    public async Task MarkSentCommentsAsFinished_WhenTheDeveloperFinishesWithDrafts()
    {
        await kit.StartAsync();
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);
        await kit.Session.FinishAsync(TestContext.Current.CancellationToken);

        var result = await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken);

        result.Status.ShouldBe("feedback");
        result.Finished.ShouldBe(true);
    }

    [Fact]
    public async Task WakeUp_WhenTheDeveloperSendsDuringTheWait()
    {
        var waiting = Feedback.WaitAsync(kit.Session, TimeSpan.FromMinutes(10), null, TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        kit.Session.AgentWaiting.ShouldBeTrue();

        await kit.StartAsync();
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);

        (await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).Status.ShouldBe("feedback");
        kit.Session.AgentWaiting.ShouldBeFalse();
    }

    [Fact]
    public async Task CountAWatchersCheck_AsTheAgentWaiting()
    {
        var check = Feedback.PeekAsync(kit.Session, TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        kit.Session.AgentWaiting.ShouldBeTrue();
        kit.Announced.ShouldContain("agent-status");

        kit.Time.Advance(TimeSpan.FromSeconds(61));
        (await check.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).Status.ShouldBe("none");
        kit.Session.AgentWaiting.ShouldBeTrue();

        kit.Time.Advance(AgentPresence.Grace);
        kit.Session.AgentWaiting.ShouldBeFalse();
    }

    [Fact]
    public async Task SayClosed_WhenTheSessionIsClosed()
    {
        kit.Session.Close();

        (await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken)).Status.ShouldBe("closed");
    }

    [Fact]
    public async Task SayClosedToAWatcher_SoItStopsAsking()
    {
        kit.Session.Close();

        (await Feedback.PeekAsync(kit.Session, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken)).Status.ShouldBe("closed");
    }

    [Fact]
    public async Task PeekWithoutTakingTheFeedback()
    {
        await kit.StartAsync();
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);

        (await Feedback.PeekAsync(kit.Session, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken)).Count.ShouldBe(1);
        (await Feedback.WaitAsync(kit.Session, TimeSpan.FromSeconds(5), null, TestContext.Current.CancellationToken)).Status.ShouldBe("feedback");
    }
}
