using ExoInvestigate.Investigations;
using ExoInvestigate.Kql;
using ExoInvestigate.UnitTests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace ExoInvestigate.UnitTests.Investigations;

public sealed class InsightsSessionShould : IAsyncDisposable
{
    private const string Stream = "019cd7fe-cdaa-73d7-af1e-2169d0b223f0";
    private readonly string stateDir = Path.Combine(Path.GetTempPath(), "exo-tests", Guid.NewGuid().ToString("N")[..8]);
    private readonly FakeTimeProvider time = new(DateTimeOffset.Parse("2026-10-26T23:00:00Z"));
    private readonly FakeKql kql = new();
    private readonly List<InsightsSession> sessions = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private InsightsSession NewSession(string sessionId = "session-a")
    {
        var session = new InsightsSession(kql, time, new InsightsOptions { ToolFolder = stateDir, SessionId = sessionId }, new InsightsEvents(), NullLogger<InsightsSession>.Instance);
        sessions.Add(session);
        return session;
    }

    private async Task<(InsightsSession Session, InvestigationRecord Investigation)> ConfirmedAsync()
    {
        var session = NewSession();
        var investigation = await session.StartAsync("Dead-lettered customs callback", InvestigationKinds.IndividualCase, "support request 4812", Ct);
        var scope = await session.SetScopeAsync(investigation.Id, new Scope { Environment = "stg", Service = "Contoso.Crews.Boarding", StreamId = Stream }, Ct);
        await session.ConfirmScopeAsync(investigation.Id, "page", scope.Version, Ct);
        return (session, investigation);
    }

    [Fact]
    public async Task AddTheInvestigationAsAContext_WithItsFolderAndScopeInTheHeader()
    {
        var (session, investigation) = await ConfirmedAsync();

        var header = session.Session.FindContext(investigation.Id)!.Header();

        header.ShouldContain("investigation: Dead-lettered customs callback");
        header.ShouldContain($"path: {investigation.Folder}");
        header.ShouldContain("environment: stg");
        header.ShouldContain($"id: {Stream}");
    }

    [Fact]
    public async Task StartEmpty_InAnotherClaudeSession_AndMoveAnInvestigationInWhenItIsOpened()
    {
        var first = NewSession("session-a");
        var investigation = await first.StartAsync("Dead-lettered customs callback", InvestigationKinds.IndividualCase, null, Ct);
        await first.DisposeAsync();

        var second = NewSession("session-b");
        var listed = second.EarlierSessions().ShouldHaveSingleItem();
        var opened = await second.OpenAsync(investigation.Id, Ct);

        second.Investigations.ShouldHaveSingleItem().Id.ShouldBe(investigation.Id);
        listed.Investigations.ShouldHaveSingleItem().Title.ShouldBe("Dead-lettered customs callback");
        opened.Folder.ShouldBe(investigation.Folder);
        second.EarlierSessions().ShouldBeEmpty();
    }

    [Fact]
    public async Task ShareSavedQueries_BetweenSessions()
    {
        var first = NewSession("session-a");
        await first.SaveQueryAsync("Contoso.Crews.Boarding", "Dead letters", "AppExceptions | take 10", Routes.Kql[0], Ct);

        NewSession("session-b").SavedQueriesFor("Contoso.Crews.Boarding").ShouldHaveSingleItem().Title.ShouldBe("Dead letters");
    }

    [Fact]
    public async Task RunNothing_BeforeTheDeveloperConfirmsTheScope()
    {
        var session = NewSession();
        var investigation = await session.StartAsync("Callbacks", InvestigationKinds.SystemWide, null, Ct);
        await session.SetScopeAsync(investigation.Id, new Scope { Environment = "stg" }, Ct);

        var refused = await Should.ThrowAsync<InsightsException>(() =>
            session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct));

        refused.Code.ShouldBe("scope-not-confirmed");
        kql.Sent.ShouldBeEmpty();
        session.ContextView(session.Require(investigation.Id)).Level.ShouldBe(ContextLevel.NeedsYou);
    }

    [Fact]
    public async Task AskForTheConfirmAgain_WhenTheScopeChanges()
    {
        var (session, investigation) = await ConfirmedAsync();

        await session.SetScopeAsync(investigation.Id, new Scope { Environment = "prd", StreamId = Stream }, Ct);

        session.Require(investigation.Id).Scope.Confirmed.ShouldBeFalse();
    }

    [Fact]
    public async Task TellTheAgent_WhenTheDeveloperConfirmsOnThePage()
    {
        var (session, _) = await ConfirmedAsync();

        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);

        feedback.Groups!.Single().Notices.Single().Body.ShouldContain("You may run queries now");
    }

    [Fact]
    public async Task SaveEveryRow_AndRecordTheQueryAsEvidence()
    {
        var (session, investigation) = await ConfirmedAsync();

        var outcome = await session.RunQueryAsync(investigation.Id, "Events by service", "AppEvents | where TimeGenerated > ago(20m)", null, null, null, null, Ct);

        outcome.Evidence.Status.ShouldBe(EvidenceStatuses.Done);
        outcome.Evidence.RowCount.ShouldBe(196);
        outcome.Evidence.Environment.ShouldBe("stg");
        outcome.Evidence.Target!.Workspace.ShouldBe("77777777-7777-4777-8777-777777777777");
        File.Exists(outcome.Evidence.DataFile).ShouldBeTrue();
        session.Rows(outcome.Evidence.Id, 190, 100, null, null).Rows.Count.ShouldBe(6);
    }

    [Fact]
    public async Task ApplyALittleMoreTimeThanTheQueryAsks_SoTheStoreNeverClipsIt()
    {
        var (session, investigation) = await ConfirmedAsync();

        await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(6h)", null, null, null, null, Ct);

        kql.Sent.Single().Timespan.ShouldBe("PT7H");
    }

    [Theory]
    [InlineData("AppEvents | where TimeGenerated >= datetime(2026-10-01T10:00:00Z)")]
    [InlineData("let lookback = 30d; AppEvents | where TimeGenerated > ago(lookback)")]
    [InlineData("AppEvents | where TimeGenerated > now(-30d)")]
    [InlineData("AppEvents | where TimeGenerated between (datetime(2026-10-20) .. ago(1h))")]
    public async Task AskForTheWindow_WhenTheQuerysRangeCannotBeRead(string query)
    {
        var (session, investigation) = await ConfirmedAsync();

        var refused = await Should.ThrowAsync<InsightsException>(() => session.RunQueryAsync(investigation.Id, "Events", query, null, null, null, null, Ct));

        refused.Code.ShouldBe("ask-for-window");
        kql.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReadTheWindowTheEngineerChose_ForAQueryWithFixedDates()
    {
        var session = NewSession();
        var investigation = await session.StartAsync("Callbacks", InvestigationKinds.SystemWide, null, Ct);
        var scope = await session.SetScopeAsync(investigation.Id, new Scope
        {
            Environment = "stg",
            Rung = 3,
            From = DateTimeOffset.Parse("2026-10-01T10:00:00Z"),
            To = DateTimeOffset.Parse("2026-10-01T14:00:00Z"),
        }, Ct);
        await session.ConfirmScopeAsync(investigation.Id, "page", scope.Version, Ct);

        var outcome = await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated between (datetime(2026-09-01) .. datetime(2026-10-01T14:00:00Z))", null, null, null, null, Ct);

        kql.Sent.Single().Timespan.ShouldBe("2026-10-01T10:00:00Z/2026-10-01T14:00:00Z");
        outcome.Evidence.Warnings.ShouldContain(w => w.Contains("dates outside the scope's range"));
    }

    [Fact]
    public async Task RefuseAConfirmForAScopeThatChangedSinceItWasShown()
    {
        var session = NewSession();
        var investigation = await session.StartAsync("Callbacks", InvestigationKinds.SystemWide, null, Ct);
        var shownVersion = (await session.SetScopeAsync(investigation.Id, new Scope { Environment = "stg" }, Ct)).Version;
        await session.SetScopeAsync(investigation.Id, new Scope { Environment = "prd" }, Ct);

        var refused = await Should.ThrowAsync<InsightsException>(() => session.ConfirmScopeAsync(investigation.Id, "page", shownVersion, Ct));

        refused.Code.ShouldBe("scope-changed");
        session.Require(investigation.Id).Scope.Confirmed.ShouldBeFalse();
    }

    [Fact]
    public async Task AskTheEngineer_BeforeQueryingAnotherStoreThanTheOneConfirmed()
    {
        var (session, investigation) = await ConfirmedAsync();
        var production = new KqlTarget(Routes.AppInsights, App: "contoso-prd-cargobooking-appi", ResourceGroup: "contoso-prd-cargobooking-rg", Subscription: "Contoso Production");

        var refused = await Should.ThrowAsync<InsightsException>(() =>
            session.RunQueryAsync(investigation.Id, "Requests", "requests | where timestamp > ago(1h)", production, null, null, null, Ct));

        refused.Code.ShouldBe("ask-to-change-target");
        kql.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseAnAdxQueryWithoutATimeFilter()
    {
        var session = NewSession();
        var investigation = await session.StartAsync("Callbacks", InvestigationKinds.SystemWide, null, Ct);
        var scope = await session.SetScopeAsync(investigation.Id, new Scope
        {
            Environment = "stg",
            Target = new KqlTarget(Routes.Adx, Cluster: "https://exo.westeurope.kusto.windows.net", Database: "Telemetry"),
        }, Ct);
        await session.ConfirmScopeAsync(investigation.Id, "page", scope.Version, Ct);

        var refused = await Should.ThrowAsync<InsightsException>(() => session.RunQueryAsync(investigation.Id, "Events", "Events | take 10", null, null, null, null, Ct));

        refused.Code.ShouldBe("needs-time-filter");
    }

    [Fact]
    public async Task ShowAQueryThatFailedInAnUnexpectedWay_AsFailed_NotRunning()
    {
        var (session, investigation) = await ConfirmedAsync();
        kql.Failure = new IOException("disk full");

        await Should.ThrowAsync<InsightsException>(() =>
            session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct));

        var evidence = session.Require(investigation.Id).Evidence.Single();
        evidence.Status.ShouldBe(EvidenceStatuses.Failed);
        evidence.Error.ShouldBe("The query failed: disk full");
    }

    [Fact]
    public async Task SayAPartialResultIsPartial()
    {
        var (session, investigation) = await ConfirmedAsync();
        kql.Answer = Fixtures.Table(Fixtures.Events) with { Partial = "The result passed the 64 MB limit." };

        var outcome = await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct);

        outcome.Evidence.Capped.ShouldBeTrue();
        outcome.Evidence.Warnings.ShouldContain(w => w.Contains("only part of the result"));
    }

    [Fact]
    public async Task WidenTo7DaysOnItsOwn_ButAskTheDeveloperBeforeGoingWider()
    {
        var (session, investigation) = await ConfirmedAsync();

        var widened = await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(3d)", null, null, null, null, Ct);
        var refused = await Should.ThrowAsync<InsightsException>(() =>
            session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(30d)", null, null, null, null, Ct));

        widened.Evidence.Warnings.ShouldContain(w => w.Contains("Widened from 24 hours to 7 days"));
        session.Require(investigation.Id).Scope.Rung.ShouldBe(2);
        refused.Code.ShouldBe("ask-to-widen");
        (await Should.ThrowAsync<InsightsException>(() => session.WidenAsync(investigation.Id, Ct))).Code.ShouldBe("ask-to-widen");
    }

    [Fact]
    public async Task RefuseAManagementCommand()
    {
        var (session, investigation) = await ConfirmedAsync();

        var refused = await Should.ThrowAsync<InsightsException>(() =>
            session.RunQueryAsync(investigation.Id, "Drop", ".drop table AppEvents", null, null, null, null, Ct));

        refused.Code.ShouldBe("refused");
        kql.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task StopAThrottledRead_AndShowItAsStopped()
    {
        var (session, investigation) = await ConfirmedAsync();
        kql.Failure = new KqlFailedException("too many requests", throttled: true);

        await Should.ThrowAsync<InsightsException>(() =>
            session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct));

        session.Require(investigation.Id).Evidence.Single().Status.ShouldBe(EvidenceStatuses.Stopped);
    }

    [Fact]
    public async Task SayARowCapWasHit_SoAPartialResultNeverLooksComplete()
    {
        var (session, investigation) = await ConfirmedAsync();

        var outcome = await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, rowCap: 100, null, Ct);

        outcome.Evidence.Capped.ShouldBeTrue();
        outcome.Evidence.RowCount.ShouldBe(100);
        outcome.Evidence.Warnings.ShouldContain(w => w.Contains("row cap of 100"));
    }

    [Fact]
    public async Task ShowAFindingWithoutEvidence_AsUnbacked_AndOneOnLogsAlone_AsWeak()
    {
        var (session, investigation) = await ConfirmedAsync();
        var query = await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct);

        await session.AddFindingAsync(investigation.Id, "Callbacks stop for 12 minutes", [], null, null, null, AuthorKinds.Agent, Ct);
        await session.AddFindingAsync(investigation.Id, "The worker logs stop before the failure", [query.Evidence.Id], null, null, "time gap", AuthorKinds.Agent, Ct);

        var findings = session.View(investigation.Id).Findings;
        findings[0].Strength.ShouldBe("unbacked");
        findings[1].StrengthLabel.ShouldBe("log only");
        findings[1].Weak.ShouldNotBeNull();
    }

    [Fact]
    public async Task ShowAFindingOnTheStream_AsInTheStream()
    {
        var (session, investigation) = await ConfirmedAsync();
        var stream = await session.AddMcpEvidenceAsync(investigation.Id, new McpEvidence(
            EvidenceKinds.Stream, "Cargo booking stream", "cargo-booking", "read_event_stream", null, "stg",
            Fixtures.Json("""[{"eventNumber":41,"eventType":"AccountClosed","body":{"OccurredAt":"2026-10-26T11:12:40Z"}}]"""),
            null, 1, true, null, false, null, null), Ct);

        var finding = await session.AddFindingAsync(investigation.Id, "The callback came after the account closed", [stream.Id], null, null, null, AuthorKinds.Agent, Ct);

        session.View(investigation.Id).Findings.Single(f => f.Id == finding.Id).StrengthLabel.ShouldBe("in the stream");
    }

    [Fact]
    public async Task LetOnlyTheDeveloperConfirmOrRejectAFinding()
    {
        var (session, investigation) = await ConfirmedAsync();
        var finding = await session.AddFindingAsync(investigation.Id, "Callbacks fail after close", [], null, null, null, AuthorKinds.Agent, Ct);

        var refused = await Should.ThrowAsync<InsightsException>(() =>
            session.AgentUpdateFindingAsync(finding.Id, null, null, null, FindingStatuses.Confirmed, null, null, Ct));

        refused.Code.ShouldBe("developer-only");
    }

    [Fact]
    public async Task PutAConfirmedFindingInTheReport_AndTellTheAgent()
    {
        var (session, investigation) = await ConfirmedAsync();
        await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        var finding = await session.AddFindingAsync(investigation.Id, "Callbacks fail after close", [], null, null, null, AuthorKinds.Agent, Ct);

        await session.DecideFindingAsync(finding.Id, FindingStatuses.Confirmed, null, Ct);

        session.View(investigation.Id).Report.Order.ShouldBe([finding.Id]);
        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        feedback.Groups!.Single().Notices.Single().Title.ShouldBe("The developer set a finding to confirmed");
    }

    [Fact]
    public async Task KeepTheEngineersDecision_WhenTheAgentTriesToChangeItsStatus()
    {
        var (session, investigation) = await ConfirmedAsync();
        var finding = await session.AddFindingAsync(investigation.Id, "Callbacks fail after close", [], null, null, null, AuthorKinds.Agent, Ct);
        await session.DecideFindingAsync(finding.Id, FindingStatuses.Rejected, null, Ct);

        var refused = await Should.ThrowAsync<InsightsException>(() =>
            session.AgentUpdateFindingAsync(finding.Id, null, null, null, FindingStatuses.Open, null, null, Ct));

        refused.Code.ShouldBe("developer-decided");
    }

    [Fact]
    public async Task KeepAConfirmedFindingConfirmed_WhenTheAgentSendsEvidenceItAlreadyHas()
    {
        var (session, investigation) = await ConfirmedAsync();
        var query = await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct);
        var finding = await session.AddFindingAsync(investigation.Id, "Callbacks fail after close", [query.Evidence.Id], null, null, null, AuthorKinds.Agent, Ct);
        await session.DecideFindingAsync(finding.Id, FindingStatuses.Confirmed, null, Ct);

        await session.AgentUpdateFindingAsync(finding.Id, null, [query.Evidence.Id], "Same proof.", null, null, null, Ct);

        session.View(investigation.Id).Findings.Single().Status.ShouldBe(FindingStatuses.Confirmed);
    }

    [Fact]
    public async Task OpenADecidedFindingAgain_WhenTheAgentChangesWhatItSays()
    {
        var (session, investigation) = await ConfirmedAsync();
        var finding = await session.AddFindingAsync(investigation.Id, "Callbacks fail after close", [], null, null, null, AuthorKinds.Agent, Ct);
        await session.DecideFindingAsync(finding.Id, FindingStatuses.Confirmed, null, Ct);

        await session.AgentUpdateFindingAsync(finding.Id, "Every callback after unloading fails", null, null, null, null, null, Ct);

        session.View(investigation.Id).Findings.Single().Status.ShouldBe(FindingStatuses.Open);
    }

    [Fact]
    public async Task AskTheAgentForEvidence_WhenTheDeveloperAddsAFinding()
    {
        var (session, investigation) = await ConfirmedAsync();
        await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);

        await session.AddFindingAsync(investigation.Id, "The spike starts at 10:02", [], null, null, null, AuthorKinds.Developer, Ct);

        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        feedback.Groups!.Single().Notices.Single().Body.ShouldContain("link the evidence");
    }

    [Fact]
    public async Task WriteARedactedReportWhenFinished_AndTellTheAgentTheNextSteps()
    {
        var (session, investigation) = await ConfirmedAsync();
        var finding = await session.AddFindingAsync(investigation.Id, "Customer +447700900123 got a callback after close", [], null, null, null, AuthorKinds.Agent, Ct);
        await session.DecideFindingAsync(finding.Id, FindingStatuses.Confirmed, null, Ct);
        await session.SetReportSectionAsync(investigation.Id, ReportSections.Summary, "Customs callbacks fail after the booking closes.", Ct);
        await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);

        var finished = await session.FinishAsync(investigation.Id, "resolved", new ReportOptions(false, false), Ct);

        var report = await File.ReadAllTextAsync(finished.ReportFile!, Ct);
        report.ShouldContain("### Summary\n\nCustoms callbacks fail after the booking closes.");
        report.ShouldContain("Customer [redacted] got a callback");
        report.ShouldNotContain("447700900123");
        var feedback = await new AgentFeedback(time).WaitAsync(session.Session, TimeSpan.FromSeconds(5), null, Ct);
        feedback.Groups!.Single().Notices.Single().Body.ShouldContain("propose_next_steps");
        session.ContextView(session.Require(investigation.Id)).Level.ShouldBe(ContextLevel.Done);
    }

    [Fact]
    public async Task LeaveOpenFindingsOutOfTheReport_UnlessTheDeveloperChoosesThem()
    {
        var (session, investigation) = await ConfirmedAsync();
        var finding = await session.AddFindingAsync(investigation.Id, "The deploy caused it", [], null, null, null, AuthorKinds.Agent, Ct);
        await session.AgentUpdateFindingAsync(finding.Id, null, null, null, FindingStatuses.Inconclusive, null, inReport: true, Ct);

        session.ReportPreview(investigation.Id, new ReportOptions(false, false)).Markdown.ShouldNotContain("The deploy caused it");
        session.ReportPreview(investigation.Id, new ReportOptions(true, false)).Markdown.ShouldContain("The deploy caused it");
    }

    [Fact]
    public async Task RefuseANextStepThatChangesThings_UntilTheDeveloperConfirmsIt()
    {
        var (session, investigation) = await ConfirmedAsync();
        var step = (await session.ProposeNextStepsAsync(investigation.Id, [("Update work item 123456", true)], AuthorKinds.Agent, Ct)).Single();

        (await Should.ThrowAsync<InsightsException>(() => session.MarkNextStepDoneAsync(investigation.Id, step.Id, null, Ct))).Code.ShouldBe("not-confirmed");
        await session.UpdateNextStepAsync(investigation.Id, step.Id, confirmed: true, null, Ct);

        (await session.MarkNextStepDoneAsync(investigation.Id, step.Id, "Updated", Ct)).Done.ShouldBeTrue();
    }

    [Fact]
    public async Task OfferTheQueriesSavedForTheService()
    {
        var (session, investigation) = await ConfirmedAsync();
        var query = await session.RunQueryAsync(investigation.Id, "Boarding events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct);

        await session.SaveEvidenceQueryAsync(query.Evidence.Id, Ct);

        session.SavedQueriesFor("contoso.crews.boarding").Single().Title.ShouldBe("Boarding events");
    }

    [Fact]
    public async Task KeepTheInvestigationForTheNextSession()
    {
        var (first, investigation) = await ConfirmedAsync();
        await first.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct);

        var second = NewSession();

        var view = second.View(investigation.Id);
        view.Evidence.Single().RowCount.ShouldBe(196);
        view.Scope.Preflight.ShouldBe("confirmed");
        second.Session.FindContext(investigation.Id).ShouldNotBeNull();
    }

    [Fact]
    public async Task BuildTimelineLanesPerService_FromTheRowsRead()
    {
        var (session, investigation) = await ConfirmedAsync();
        await session.RunQueryAsync(investigation.Id, "Events", "AppEvents | where TimeGenerated > ago(1h)", null, null, null, null, Ct);

        var timeline = session.TimelineOf(investigation.Id, null);

        timeline.Lanes.Select(l => l.Name).ShouldContain("contoso-trade-tradelog-outbox");
        timeline.Lanes.Single(l => l.Name == "contoso-trade-tradelog-outbox").Points.Count.ShouldBe(78);
    }

    [Fact]
    public async Task KeepSummaryRowsOffTheTimeline()
    {
        var (session, investigation) = await ConfirmedAsync();
        await session.RunQueryAsync(investigation.Id, "Events per service", "AppEvents | where TimeGenerated > ago(1h) | summarize n = count() by AppRoleName", null, null, null, null, Ct);

        session.TimelineOf(investigation.Id, null).Lanes.ShouldBeEmpty();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var session in sessions)
        {
            await session.DisposeAsync();
        }

        if (Directory.Exists(stateDir))
        {
            Directory.Delete(stateDir, recursive: true);
        }
    }
}
