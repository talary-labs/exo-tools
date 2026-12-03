using ExoRelease.AzureDevOps;
using ExoRelease.Git;
using ExoRelease.Release;
using ExoRelease.UnitTests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace ExoRelease.UnitTests.Release;

public sealed class ReleaseSessionShould : IAsyncDisposable
{
    private const string Change = "f8ac29ab7431af17deb0cf79549ccadfcef2d6a2";
    private readonly string stateDir = Path.Combine(Path.GetTempPath(), "exo-tests", Guid.NewGuid().ToString("N")[..8]);
    private readonly FakeTimeProvider time = new(DateTimeOffset.Parse("2026-10-26T12:00:00Z"));
    private readonly FakePipelines pipelines = new();
    private WatchAnalysisShould.FakeGit git = new(later => later.StartsWith("f8ac29ab") || later.StartsWith("d194a873"));
    private ReleaseSession? current;

    private string SessionDir => Path.Combine(stateDir, "sessions", "session-a");

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private ReleaseSession NewSession(string sessionId = "session-a") =>
        current = new ReleaseSession(pipelines, new LocatingGit(git), time, new ReleaseOptions { ToolFolder = stateDir, SessionId = sessionId }, new ReleaseEvents(), NullLogger<ReleaseSession>.Instance);

    [Fact]
    public async Task ListTheRepoAsAContext_WithItsLocalPathInTheHeader()
    {
        var session = NewSession();

        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        session.Session.FindContext(repo.Id)!.Header().ShouldContain("repo: Contoso.Crews.Boarding");
        session.Session.FindContext(repo.Id)!.Header().ShouldContain("branch: main");
    }

    [Fact]
    public async Task TellTheAgentAboutAFailure_WithTheEndOfTheFailedLog()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        await session.WatchAsync(repo.Id, Change, null, toldAgent: false, Ct);

        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        var notice = feedback.Groups!.Single().Notices.Single();
        notice.Title.ShouldBe("Contoso.Crews.Boarding failed at Staging Service Tests");
        notice.Body.ShouldContain("classify_failure");
        notice.Body.ShouldContain("Finishing: Run Service Tests");
    }

    [Fact]
    public async Task TellTheAgentEachOutcomeOnce()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        await session.WatchAsync(repo.Id, Change, null, toldAgent: false, Ct);
        await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);

        await session.RefreshAsync(repo.Id, Ct);

        (await session.Session.Conversation.ReadAsync(s => s.Notices.Count(n => n.DeliveredAt is null), Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TellTheAgentTheChangeIsReleased_WhenALaterRunPassesProd()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await session.ProposeFollowUpsAsync(watch.Id, [(Outcomes.Released, "Close task 1234", true)], AuthorKinds.Agent, Ct);

        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun), Fixtures.Run(Fixtures.ReleasedRun)];
        await session.RefreshAsync(repo.Id, Ct);

        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        var notice = feedback.Groups!.Single().Notices.Single();
        notice.Title.ShouldStartWith("Released to Prod");
        notice.Body.ShouldContain("NOT confirmed: ask the developer before doing it");
    }

    [Fact]
    public async Task RefuseToMarkAFollowUpDone_UntilTheDeveloperConfirmsIt()
    {
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        var followUp = (await session.ProposeFollowUpsAsync(watch.Id, [(Outcomes.Released, "Raise the next pull request", true)], AuthorKinds.Agent, Ct))[0];

        var refused = await Should.ThrowAsync<ReleaseException>(() => session.MarkFollowUpDoneAsync(watch.Id, followUp.Id, null, Ct));
        refused.Code.ShouldBe("not-confirmed");

        await session.UpdateFollowUpAsync(watch.Id, followUp.Id, confirmed: true, text: null, Ct);
        (await session.MarkFollowUpDoneAsync(watch.Id, followUp.Id, "Raised PR 4813", Ct)).Done.ShouldBeTrue();
    }

    [Fact]
    public async Task LetAFollowUpThatOnlyReadsRunOnItsOwn()
    {
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);

        var followUp = (await session.ProposeFollowUpsAsync(watch.Id, [(Outcomes.Failed, "Read the failed log and find the cause", false)], AuthorKinds.Agent, Ct))[0];

        followUp.MayRun.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseAnOutcomeItDoesNotKnow()
    {
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);

        await Should.ThrowAsync<ReleaseException>(() => session.ProposeFollowUpsAsync(watch.Id, [("deployed", "x", false)], AuthorKinds.Agent, Ct));
    }

    [Fact]
    public async Task CarryOnWithOpenWatches_InANewSession()
    {
        var first = NewSession();
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await first.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await first.DisposeAsync();

        var second = NewSession();

        second.Watches(repo.Id).ShouldHaveSingleItem().Id.ShouldBe(watch.Id);
        second.Session.FindContext(repo.Id).ShouldNotBeNull();
    }

    [Fact]
    public async Task StopEveryWatch_WhenTheDeveloperFinishes()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);

        await session.Session.FinishAsync(Ct);

        session.Watches(repo.Id).ShouldAllBe(w => w.Stopped);
        session.SnapshotOf(repo.Id).ShouldBe(RepoSnapshot.Empty);
        (await session.SessionViewAsync(Ct)).Finished.ShouldBeTrue();
    }

    [Fact]
    public async Task StartEmpty_InAnotherClaudeSession()
    {
        var first = NewSession("session-a");
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        await first.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await first.DisposeAsync();

        var second = NewSession("session-b");

        second.Repos.ShouldBeEmpty();
        second.Session.FindContext(repo.Id).ShouldBeNull();
    }

    [Fact]
    public async Task MoveAWatchFromAnEarlierSession_WhenTheAgentWatchesTheSameChange()
    {
        var first = NewSession("session-a");
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await first.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await first.ProposeFollowUpsAsync(watch.Id, [(Outcomes.Released, "Close task 1234", true)], AuthorKinds.Agent, Ct);
        await first.DisposeAsync();

        var second = NewSession("session-b");
        await second.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var again = await second.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await second.DisposeAsync();

        again.Id.ShouldBe(watch.Id);
        again.FollowUps.ShouldHaveSingleItem().Text.ShouldBe("Close task 1234");
        NewSession("session-a").Watches(repo.Id).ShouldBeEmpty();
    }

    [Fact]
    public async Task BringInAWatchFromAnEarlierSession_WithItsRepo()
    {
        var first = NewSession("session-a");
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await first.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await first.DisposeAsync();

        var second = NewSession("session-b");
        var earlier = second.EarlierSessions().ShouldHaveSingleItem();
        var brought = await second.BringInAsync(earlier.SessionId, watch.Id, Ct);

        earlier.SessionId.ShouldBe("session-a");
        brought.Id.ShouldBe(watch.Id);
        second.Session.FindContext(repo.Id).ShouldNotBeNull();
        second.EarlierSessions().ShouldBeEmpty();
    }

    [Fact]
    public async Task KeepAWatchInItsSession_WhileThatSessionStillRuns()
    {
        var first = NewSession("session-a");
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await first.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        using var other = System.Diagnostics.Process.GetProcesses().First(p => p.Id != Environment.ProcessId && SafeStart(p) is not null);
        ToolClaim.Write(Path.Combine(SessionDir, "claim.json"), new ClaimInfo(1, other.Id, 1, "t", "s", SafeStart(other)!.Value.ToUniversalTime().AddSeconds(5)));

        var second = NewSession("session-b");
        await second.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var own = await second.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);

        own.Id.ShouldNotBe(watch.Id);
        second.EarlierSessions().ShouldHaveSingleItem().Running.ShouldBeTrue();
        (await Should.ThrowAsync<ReleaseException>(() => second.BringInAsync("session-a", watch.Id, Ct))).Code.ShouldBe("session-running");
    }

    [Fact]
    public async Task RefuseToClaimTheState_WhenAnotherRunningProcessHoldsIt()
    {
        Directory.CreateDirectory(SessionDir);
        using var other = System.Diagnostics.Process.GetProcesses().First(p => p.Id != Environment.ProcessId && SafeStart(p) is not null);
        ToolClaim.Write(Path.Combine(SessionDir, "claim.json"), new ClaimInfo(1, other.Id, 1, "t", "s", SafeStart(other)!.Value.ToUniversalTime().AddSeconds(5)));
        var session = NewSession();

        Should.Throw<ReleaseException>(() => session.Claim(5000, "token", takeOver: false)).Code.ShouldBe("held-by-other-session");
        session.Claim(5000, "token", takeOver: true);
        ToolClaim.Read(Path.Combine(SessionDir, "claim.json"))!.Pid.ShouldBe(Environment.ProcessId);
    }

    [Fact]
    public async Task GiveTheEndOfTheFailedStepsLog()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        var log = await session.StageLogAsync(repo.Id, $"{Fixtures.FailedRun}/StagingServiceTests", 5, Ct);

        log.StepName.ShouldBe("Run Service Tests");
        log.Lines.Count.ShouldBe(5);
        log.Lines[^1].ShouldBe("##[section]Finishing: Run Service Tests");
    }

    [Fact]
    public async Task StayOpen_WhenAStaleClaimNamesAProcessThatEnded()
    {
        Directory.CreateDirectory(SessionDir);
        ToolClaim.Write(Path.Combine(SessionDir, "claim.json"), new ClaimInfo(1, 999_999, 1, "t", "s", DateTime.UtcNow));
        var session = NewSession();

        session.CheckClaim();
        session.Claim(5000, "token", takeOver: false);
        session.CheckClaim();

        session.TakenOver.ShouldBeFalse();
        session.Session.Closed.ShouldBeFalse();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task TellTheAgentAgain_WhenTheDeveloperReopensACoveredFailure()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, Change, null, toldAgent: false, Ct);
        await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun), Fixtures.Run(Fixtures.ReleasedRun)];
        await session.RefreshAsync(repo.Id, Ct);
        await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);

        await session.ReopenCoveredAsync(watch.Id, $"{Fixtures.FailedRun}/StagingServiceTests", Ct);

        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        feedback.Groups!.Single().Notices.ShouldContain(n => n.Title.Contains("failed at Staging Service Tests"));
    }

    [Fact]
    public async Task TellAnOutcomeOnce_WhenTwoRefreshesRunAtOnce()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun), Fixtures.Run(Fixtures.ReleasedRun)];

        await Task.WhenAll(session.RefreshAsync(repo.Id, Ct), session.RefreshAsync(repo.Id, Ct), session.RefreshAsync(repo.Id, Ct));

        (await session.Session.Conversation.ReadAsync(s => s.Notices.Count(n => n.Kind == "watch-released"), Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task WatchAnActivePullRequest_AndFollowItsMergeCommitOnceItCompletes()
    {
        pipelines.Runs = [Fixtures.Run(884372), Fixtures.Run(Fixtures.FailedRun)];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "active", "3300838a0000000000000000000000000000000", "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        var watch = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);
        watch.AwaitingMerge.ShouldBeTrue();
        watch.Title.ShouldBe("Describe MCP access by role");
        (await session.ViewAsync(watch, Ct)).Rows.ShouldHaveSingleItem().RunId.ShouldBe(884372);

        pipelines.PullRequest = pipelines.PullRequest with { Status = "completed", MergeCommit = Change };
        await session.RefreshAsync(repo.Id, Ct);

        watch.Commit.ShouldBe(Change);
        (await session.ViewAsync(watch, Ct)).Rows.Select(r => r.RunId).ShouldBe([884372, Fixtures.FailedRun]);
    }

    [Fact]
    public async Task FollowThePipelinesThatAMergedChangesRunsStarted()
    {
        var older = Fixtures.Run(Fixtures.ReleasedRun) with { Id = 870000, QueueTime = DateTimeOffset.Parse("2026-10-01T00:00:00Z"), SourceVersion = "aaaa" };
        pipelines.TimelineOf[older.Id] = Fixtures.ReleasedRun;
        pipelines.Runs = [Fixtures.Run(884372), Fixtures.Run(Fixtures.FailedRun), older];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "active", null, "");
        var deploy = Triggered(990001, startedBy: Fixtures.FailedRun);
        var test = Triggered(990002, startedBy: 990001) with { DefinitionId = 9002, DefinitionName = "Contoso.Platform.Tests" };
        pipelines.TriggeredRuns = [test, deploy, Triggered(990003, startedBy: 123)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);

        pipelines.PullRequest = pipelines.PullRequest with { Status = "completed", MergeCommit = Change };
        await session.RefreshAsync(repo.Id, Ct);
        // A refresh reads the runs before it learns of the merge, so the next one reads the runs the merge started.
        pipelines.TriggeredReads.ShouldBe(0);
        await session.RefreshAsync(repo.Id, Ct);

        pipelines.TriggeredSince.ShouldBe(Fixtures.Run(Fixtures.FailedRun).QueueTime);
        (await session.ViewAsync(watch, Ct)).Rows.Select(r => r.RunId).ShouldBe([884372, Fixtures.FailedRun, 990001, 990002]);
    }

    [Fact]
    public async Task StillShowTheRepoRuns_WhenTheRunsTheyStartedCannotBeRead()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        pipelines.TriggeredFails = true;
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        var watch = await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await session.RefreshAsync(repo.Id, Ct);

        pipelines.TriggeredReads.ShouldBe(1);
        session.SnapshotOf(repo.Id).State.ShouldBe(AzureDevOpsState.Ok);
        (await session.ViewAsync(watch, Ct)).Rows.ShouldHaveSingleItem().RunId.ShouldBe(Fixtures.FailedRun);
    }

    [Fact]
    public async Task RenameTheWatch_WhenItsActivePullRequestIsRenamed()
    {
        pipelines.Runs = [Fixtures.Run(884372)];
        pipelines.PullRequest = new PullRequestInfo(114702, "Story 253114: Create the ADX alert rules under new names", "active", null, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, null, 114702, toldAgent: true, Ct);

        pipelines.PullRequest = pipelines.PullRequest with { Title = "Story 253114: Move the SLO alerts to ADX" };
        await session.RefreshAsync(repo.Id, Ct);

        watch.Title.ShouldBe("Story 253114: Move the SLO alerts to ADX");
        (await session.ContextViewAsync(repo, Ct)).Watches.ShouldHaveSingleItem().Title.ShouldBe("Story 253114: Move the SLO alerts to ADX");
    }

    [Fact]
    public async Task KeepOneRepo_ForEveryWorktreeOfIt()
    {
        var session = NewSession();

        var first = await session.OpenRepoAsync("C:/src/worktrees/Contoso.Crews.Boarding/a", Ct);
        var second = await session.OpenRepoAsync("C:/src/worktrees/Contoso.Crews.Boarding/b", Ct);

        second.Id.ShouldBe(first.Id);
        session.Repos.ShouldHaveSingleItem().Root.ShouldBe("C:/src/worktrees/Contoso.Crews.Boarding/b");
    }

    [Fact]
    public async Task LeaveOutARepoWhoseWatchesAllStopped_UntilTheAgentOpensIt()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.ReleasedRun)];
        var earlier = NewSession();
        var repo = await earlier.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await earlier.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await earlier.StopWatchAsync(watch.Id, Ct);
        await earlier.DisposeAsync();

        var session = NewSession();
        (await session.SessionViewAsync(Ct)).Contexts.ShouldBeEmpty();

        await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        (await session.SessionViewAsync(Ct)).Contexts.ShouldHaveSingleItem().Id.ShouldBe(repo.Id);
    }

    /// <summary>A run of another repo's pipeline that the completion of <paramref name="startedBy"/> started.</summary>
    private PipelineRun Triggered(int id, int startedBy)
    {
        pipelines.TimelineOf[id] = Fixtures.ReleasedRun;
        return Fixtures.Run(Fixtures.ReleasedRun) with
        {
            Id = id,
            DefinitionId = 9001,
            DefinitionName = "Contoso.Platform.Deploy",
            Reason = "resourceTrigger",
            TriggeredByRunId = startedBy,
        };
    }

    [Fact]
    public async Task TellTheAgentThePullRequestMerged_WhenAWatchedActivePullRequestCompletes()
    {
        pipelines.Runs = [Fixtures.Run(884372)];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "active", null, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);
        await session.ProposeFollowUpsAsync(watch.Id, [(Outcomes.Merged, "Close bug 1234", true)], AuthorKinds.Agent, Ct);

        pipelines.PullRequest = pipelines.PullRequest with { Status = "completed", MergeCommit = Change };
        await session.RefreshAsync(repo.Id, Ct);

        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        var notice = feedback.Groups!.Single().Notices.ShouldHaveSingleItem();
        notice.Kind.ShouldBe("watch-merged");
        notice.Title.ShouldBe("Merged: Describe MCP access by role");
        notice.Body.ShouldContain("Close bug 1234");
    }

    [Fact]
    public async Task HoldBackNoticesAboutARepo_UntilTheNewSessionOpensIt()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var first = NewSession();
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        await first.WatchAsync(repo.Id, Change, null, toldAgent: false, Ct);
        await first.DisposeAsync();

        var second = NewSession();
        second.Claim(0, "token", takeOver: false);
        var before = await new AgentFeedback(time).PeekAsync(second.Session, TimeSpan.Zero, Ct);
        await second.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var after = await new AgentFeedback(time).PeekAsync(second.Session, TimeSpan.Zero, Ct);

        before.Status.ShouldBe("none");
        after.Status.ShouldBe("feedback");
    }

    [Fact]
    public async Task WatchACommitThatMergedAPullRequest_AsThatPullRequest()
    {
        git = new WatchAnalysisShould.FakeGit(later => later.StartsWith("f8ac29ab"), "Merged PR 101601: Describe MCP access by role");
        pipelines.Runs = [Fixtures.Run(884372), Fixtures.Run(Fixtures.FailedRun)];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "completed", Change, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        var byCommit = await session.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        var byPullRequest = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);

        byCommit.PullRequestId.ShouldBe(101601);
        byCommit.Title.ShouldBe("Describe MCP access by role");
        byPullRequest.Id.ShouldBe(byCommit.Id);
    }

    [Fact]
    public async Task RefuseToWatchAnAbandonedPullRequest()
    {
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "abandoned", null, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        (await Should.ThrowAsync<ReleaseException>(() => session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct))).Code.ShouldBe("abandoned");
    }

    [Fact]
    public async Task StopTellingTheAgent_OnceAWatchedPullRequestIsAbandoned()
    {
        pipelines.Runs = [Fixtures.Run(884372)];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "active", null, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        var watch = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);

        pipelines.PullRequest = pipelines.PullRequest with { Status = "abandoned" };
        await session.RefreshAsync(repo.Id, Ct);

        watch.Abandoned.ShouldBeTrue();
        (await session.ViewAsync(watch, Ct)).Banner.Text.ShouldBe("The pull request was abandoned");
    }

    [Fact]
    public async Task LinkAWatchedPullRequestToAzureDevOps()
    {
        pipelines.Runs = [Fixtures.Run(884372)];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "active", null, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        var watch = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);

        var expected = repo.AzureDevOps.PullRequestUrl(101601);
        (await session.ViewAsync(watch, Ct)).PullRequestUrl.ShouldBe(expected);
        (await session.ContextViewAsync(repo, Ct)).Watches.ShouldHaveSingleItem().PullRequestUrl.ShouldBe(expected);
        expected.ShouldEndWith("/_git/Contoso.Crews.Boarding/pullrequest/101601");
    }

    [Fact]
    public async Task ReadAWatchedPullRequestsValidationRun_WhenItIsOlderThanItsPipelinesNewestRuns()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        pipelines.PullRequestRuns = [Fixtures.Run(884372)];
        pipelines.PullRequest = new PullRequestInfo(101601, "Describe MCP access by role", "active", null, "");
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);

        var watch = await session.WatchAsync(repo.Id, null, 101601, toldAgent: true, Ct);
        await session.RefreshAsync(repo.Id, Ct);

        (await session.ViewAsync(watch, Ct)).Rows.ShouldHaveSingleItem().RunId.ShouldBe(884372);
    }

    [Fact]
    public async Task ReadNothingOnItsOwn_InASessionThatNeverOpenedExoRelease()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun)];
        var first = NewSession();
        var repo = await first.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        await first.WatchAsync(repo.Id, Change, null, toldAgent: true, Ct);
        await first.DisposeAsync();
        var idle = NewSession();
        var reads = pipelines.RunsReads;

        await RunPollerAsync(idle, ticks: 3);
        pipelines.RunsReads.ShouldBe(reads);

        idle.Claim(1234, "token", takeOver: false);
        await RunPollerAsync(idle, ticks: 1, until: () => pipelines.RunsReads > reads);
        pipelines.RunsReads.ShouldBeGreaterThan(reads);
    }

    [Fact]
    public async Task LetGoOfTheTimelinesOfRunsItNoLongerReads()
    {
        pipelines.Runs = [Fixtures.Run(Fixtures.FailedRun), Fixtures.Run(Fixtures.ReleasedRun)];
        var session = NewSession();
        var repo = await session.OpenRepoAsync("C:/src/Contoso.Crews.Boarding", Ct);
        session.CachedTimelines.ShouldBe(2);

        pipelines.Runs = [Fixtures.Run(Fixtures.ReleasedRun)];
        await session.RefreshAsync(repo.Id, Ct);

        session.CachedTimelines.ShouldBe(1);
    }

    /// <summary>Runs the poller for some ticks, then waits up to two seconds for <paramref name="until"/> before stopping it.</summary>
    private async Task RunPollerAsync(ReleaseSession session, int ticks, Func<bool>? until = null)
    {
        using var poller = new ReleasePoller(session, time, NullLogger<ReleasePoller>.Instance);
        await poller.StartAsync(Ct);
        // The poller starts its timer on a background thread, so the time moves only once the timer exists.
        await Task.Delay(200, Ct);
        for (var i = 0; i < ticks; i++)
        {
            time.Advance(ReleasePoller.Tick);
            await Task.Delay(50, Ct);
        }

        for (var waited = 0; until is not null && !until() && waited < 2000; waited += 20)
        {
            await Task.Delay(20, Ct);
        }

        await poller.StopAsync(Ct);
    }

    private static DateTime? SafeStart(System.Diagnostics.Process process)
    {
        try
        {
            return process.HasExited ? null : process.StartTime;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (current is not null)
        {
            await current.DisposeAsync();
        }

        if (Directory.Exists(stateDir))
        {
            Directory.Delete(stateDir, recursive: true);
        }
    }

    private sealed class LocatingGit(IRepoGit inner) : IRepoGit
    {
        public Task<RepoLocation> LocateAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(new RepoLocation(path, Path.GetFileName(path), "https://contoso@dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Crews.Boarding"));

        public Task<string?> ResolveAsync(string root, string revision, CancellationToken cancellationToken) => inner.ResolveAsync(root, revision, cancellationToken);

        public Task<string?> SubjectAsync(string root, string commit, CancellationToken cancellationToken) => inner.SubjectAsync(root, commit, cancellationToken);

        public Task<Ancestry> IsAncestorAsync(string root, string commit, string later, CancellationToken cancellationToken) =>
            inner.IsAncestorAsync(root, commit, later, cancellationToken);
    }

    private sealed class FakePipelines : IPipelineClient
    {
        public IReadOnlyList<PipelineRun> Runs { get; set; } = [];

        public PullRequestInfo PullRequest { get; set; } = new(0, "A pull request", "completed", Change, "");

        public Task<RepoInfo> GetRepoAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken) =>
            Task.FromResult(new RepoInfo("3ee75d43-6b15-4eab-965f-0f07b34d412c", repository.Repository, "main"));

        public Task<IReadOnlyList<PipelineDefinition>> GetDefinitionsAsync(AzureDevOpsRepository repository, string repositoryId, CancellationToken cancellationToken) =>
            Task.FromResult(PipelineJson.ParseDefinitions(Fixtures.Read("definitions.json")));

        public int RunsReads { get; private set; }

        public Task<IReadOnlyList<PipelineRun>> GetRunsAsync(AzureDevOpsRepository repository, IReadOnlyList<int> definitionIds, int perDefinition, CancellationToken cancellationToken)
        {
            RunsReads++;
            return Task.FromResult(Runs);
        }

        /// <summary>Validation runs only this read returns, as for a pull request older than its pipeline's newest runs.</summary>
        public IReadOnlyList<PipelineRun> PullRequestRuns { get; set; } = [];

        public Task<IReadOnlyList<PipelineRun>> GetPullRequestRunsAsync(
            AzureDevOpsRepository repository, IReadOnlyList<int> definitionIds, int pullRequestId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PipelineRun>>([.. PullRequestRuns.Where(run => run.PullRequestId == pullRequestId)]);

        /// <summary>Runs that another run's completion started, which only the triggered read returns.</summary>
        public IReadOnlyList<PipelineRun> TriggeredRuns { get; set; } = [];

        public int TriggeredReads { get; private set; }

        public DateTimeOffset? TriggeredSince { get; private set; }

        public bool TriggeredFails { get; set; }

        public Task<IReadOnlyList<PipelineRun>> GetTriggeredRunsAsync(AzureDevOpsRepository repository, DateTimeOffset since, CancellationToken cancellationToken)
        {
            TriggeredReads++;
            TriggeredSince = since;
            return TriggeredFails
                ? throw new AzureDevOpsException(AzureDevOpsState.Error, "The read timed out.")
                : Task.FromResult(TriggeredRuns);
        }

        /// <summary>The recorded run whose timeline a made-up run reuses.</summary>
        public Dictionary<int, int> TimelineOf { get; } = [];

        public Task<IReadOnlyList<TimelineRecord>> GetTimelineAsync(AzureDevOpsRepository repository, int runId, CancellationToken cancellationToken) =>
            Task.FromResult(Fixtures.Timeline(TimelineOf.GetValueOrDefault(runId, runId)));

        public Task<IReadOnlyList<PendingApproval>> GetPendingApprovalsAsync(AzureDevOpsRepository repository, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PendingApproval>>([]);

        public Task<IReadOnlyList<string>> GetLogAsync(AzureDevOpsRepository repository, int runId, int logId, CancellationToken cancellationToken) =>
            Task.FromResult(File.Exists(Path.Combine(AppContext.BaseDirectory, "AzureDevOps", "Fixtures", $"log-{runId}-{logId}.json"))
                ? PipelineJson.ParseLog(Fixtures.Read($"log-{runId}-{logId}.json"))
                : []);

        public Task<PullRequestInfo> GetPullRequestAsync(AzureDevOpsRepository repository, int pullRequestId, CancellationToken cancellationToken) =>
            Task.FromResult(PullRequest with { Id = pullRequestId });
    }
}
