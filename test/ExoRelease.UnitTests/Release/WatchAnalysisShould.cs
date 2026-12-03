using ExoRelease.Git;
using ExoRelease.Release;
using ExoRelease.UnitTests.Support;

namespace ExoRelease.UnitTests.Release;

public sealed class WatchAnalysisShould
{
    private const string Change = "f8ac29ab7431af17deb0cf79549ccadfcef2d6a2";

    private static WatchRecord Watch(int? pullRequest = null) =>
        new() { Id = "w1", RepoId = "r1", Commit = Change, Title = "Describe MCP access by role", PullRequestId = pullRequest };

    /// <summary>Git that says every later main-branch commit contains the change, as on the real repo.</summary>
    private static FakeGit GitWithLaterCommits() =>
        new(later => later.StartsWith("f8ac29ab") || later.StartsWith("d194a873") || later.StartsWith("666032a7") || later.StartsWith("725c98e6")
            || later.StartsWith("2430db37") || later.StartsWith("9f08b88f"));

    private static async Task<WatchView> ViewAsync(WatchRecord watch, IReadOnlyList<AnalysedRun> runs, FakeGit git)
    {
        var carrying = await WatchAnalysis.RunsOfAsync(watch, "C:/src/repo", runs, [], git, TestContext.Current.CancellationToken);
        return WatchAnalysis.Watch(watch, carrying);
    }

    [Fact]
    public async Task CoverAFailure_WhenALaterRunWithTheChangePassedTheSameStage()
    {
        var view = await ViewAsync(Watch(), [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(Fixtures.ReleasedRun)], GitWithLaterCommits());

        var first = view.Rows.Single(r => r.RunId == Fixtures.FailedRun);
        var failed = first.Stages.Single(s => s.Id == "StagingServiceTests");
        failed.State.ShouldBe(StageState.Covered);
        failed.CoveredBy!.RunId.ShouldBe(Fixtures.ReleasedRun);
        view.Rows.Single(r => r.RunId == Fixtures.ReleasedRun).Later.ShouldBeTrue();
    }

    [Fact]
    public async Task NameTheLaterRunsOnTheLaneOfTheirPipeline()
    {
        var view = await ViewAsync(Watch(), [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(Fixtures.ReleasedRun)], GitWithLaterCommits());

        var lane = view.Rows.Single(r => !r.Later);
        lane.RunId.ShouldBe(Fixtures.FailedRun);
        lane.AlsoIn.ShouldHaveSingleItem().BuildNumber.ShouldBe("1.0.1819");
        lane.AlsoIn[0].Status.ShouldBe("Passed");
    }

    [Fact]
    public async Task ShowOnlyThePullRequestsValidationRun_BeforeItMerges()
    {
        var watch = new WatchRecord { Id = "w1", RepoId = "r1", Commit = "", Title = "Describe MCP access by role", PullRequestId = 101601, PullRequestStatus = PullRequestStates.Active };

        var view = await ViewAsync(watch, [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(884372)], GitWithLaterCommits());

        view.Rows.ShouldHaveSingleItem().PullRequest.ShouldBeTrue();
        view.PullRequestStatus.ShouldBe(PullRequestStates.Active);
        view.Released.ShouldBeFalse();
    }

    [Fact]
    public async Task SayItWaitsForThePullRequestToComplete_OnceItsChecksPassed()
    {
        var watch = new WatchRecord { Id = "w1", RepoId = "r1", Commit = "", Title = "Describe MCP access by role", PullRequestId = 101601, PullRequestStatus = PullRequestStates.Active };
        var passed = Fixtures.Analysed(884372);
        passed = passed with { Stages = [.. passed.Stages.Select(stage => stage with { State = StageState.Passed })] };

        var view = await ViewAsync(watch, [passed], GitWithLaterCommits());

        view.Banner.Text.ShouldBe("PR checks passed. Waiting for the pull request to complete");
        view.Banner.Level.ShouldBe(ContextLevel.Waiting);
    }

    [Fact]
    public async Task SayWhenThePullRequestWasAbandoned()
    {
        var watch = new WatchRecord { Id = "w1", RepoId = "r1", Commit = "", Title = "Describe MCP access by role", PullRequestId = 101601, PullRequestStatus = PullRequestStates.Abandoned };

        var view = await ViewAsync(watch, [Fixtures.Analysed(884372)], GitWithLaterCommits());

        view.Banner.Text.ShouldBe("The pull request was abandoned");
    }

    [Fact]
    public async Task SayReleasedViaTheLaterRun_WhenTheLaterRunPassedProd()
    {
        var view = await ViewAsync(Watch(), [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(Fixtures.ReleasedRun)], GitWithLaterCommits());

        view.Released.ShouldBeTrue();
        view.Banner.Text.ShouldBe("Released to Prod");
        view.Banner.Detail.ShouldNotBeNull().ShouldStartWith("Via a later run, 1.0.1819");
        view.Banner.Level.ShouldBe(ContextLevel.Done);
        view.Banner.State.ShouldBe(StageState.Passed);
    }

    [Fact]
    public async Task SayFailedInRed_WhenNoLaterRunCoversTheFailure()
    {
        var view = await ViewAsync(Watch(), [Fixtures.Analysed(Fixtures.FailedRun)], GitWithLaterCommits());

        view.Banner.Level.ShouldBe(ContextLevel.NeedsYou);
        view.Banner.Text.ShouldBe("Failed at Staging Service Tests");
        view.Banner.Action!.Kind.ShouldBe("log");
        view.Banner.State.ShouldBe(StageState.Failed);
    }

    [Fact]
    public async Task KeepAFailureRed_WhenTheDeveloperReopenedTheCover()
    {
        var watch = Watch();
        watch.Reopened.Add($"{Fixtures.FailedRun}/StagingServiceTests");

        var view = await ViewAsync(watch, [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(Fixtures.ReleasedRun)], GitWithLaterCommits());

        view.Rows.Single(r => r.RunId == Fixtures.FailedRun).Stages.Single(s => s.Id == "StagingServiceTests").State.ShouldBe(StageState.Failed);
    }

    [Fact]
    public async Task LeaveOutRunsThatDoNotCarryTheChange()
    {
        var view = await ViewAsync(Watch(), [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(Fixtures.ReleasedRun)], new FakeGit(later => later == Change));

        view.Rows.ShouldHaveSingleItem().RunId.ShouldBe(Fixtures.FailedRun);
    }

    [Fact]
    public async Task PutThePullRequestValidationRunFirst()
    {
        var runs = new[] { Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(884372) };

        var view = await ViewAsync(Watch(pullRequest: 101601), runs, GitWithLaterCommits());

        view.Rows[0].PullRequest.ShouldBeTrue();
        view.Rows[0].RunId.ShouldBe(884372);
    }

    [Fact]
    public async Task FindThePullRequestFromTheMergeMessage_WhenTheChangeWasWatchedByItsCommit()
    {
        var watch = new WatchRecord { Id = "w1", RepoId = "r1", Commit = Change, Title = "Merge pull request 101601 from feature/mcp into main" };

        var view = await ViewAsync(watch, [Fixtures.Analysed(Fixtures.FailedRun), Fixtures.Analysed(884372)], GitWithLaterCommits());

        view.PullRequestId.ShouldBe(101601);
        view.Rows[0].RunId.ShouldBe(884372);
    }

    [Fact]
    public async Task KeepAValidationRunBeforeTheMerge_SoItsPlanStagesNeverCountAsARelease()
    {
        var view = await ViewAsync(Watch(pullRequest: 101601), [Fixtures.Analysed(884372)], GitWithLaterCommits());

        view.Rows.ShouldHaveSingleItem().Stages.ShouldAllBe(stage => stage.Environment == null && !stage.IsEnvironment);
        view.Released.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Merge pull request 111456 from campaign/246676-pr-spn into main", 111456)]
    [InlineData("Merged PR 4812: Add customs retry on provider timeout", 4812)]
    [InlineData("Add customs retry on provider timeout", null)]
    [InlineData("Revert \"Merge pull request 12 from x\"", null)]
    public void ReadThePullRequestOfAMergeMessage(string message, int? expected) =>
        WatchAnalysis.PullRequestOf(message).ShouldBe(expected);

    [Theory]
    [InlineData("Contoso.Cargo.Inspection - CICD", "CICD")]
    [InlineData("contoso.cargo.inspection-PR", "PR")]
    [InlineData("Contoso.Cargo.Inspection", "Contoso.Cargo.Inspection")]
    [InlineData("Infra deploy", "Infra deploy")]
    public void LeaveTheRepoNameOutOfAPipelineName(string name, string expected) =>
        WatchAnalysis.ShortName(name, "Contoso.Cargo.Inspection").ShouldBe(expected);

    [Fact]
    public async Task SayNothingStartedYet_WhenNoPipelinePickedUpTheChange()
    {
        var view = await ViewAsync(Watch(), [], GitWithLaterCommits());

        view.Banner.State.ShouldBe(StageState.NotStarted);
    }

    [Fact]
    public async Task SayWhatWaitsForApproval_WhenProdWaits()
    {
        var waiting = Fixtures.Analysed(Fixtures.WaitingRun);
        var watch = new WatchRecord { Id = "w2", RepoId = "r1", Commit = waiting.Run.SourceVersion, Title = "Block a second Belt boarding" };

        var view = await ViewAsync(watch, [waiting], new FakeGit(_ => true));

        view.Banner.Text.ShouldBe("Waiting for approval to deploy to Prod");
        view.Banner.Level.ShouldBe(ContextLevel.Waiting);
        view.Banner.State.ShouldBe(StageState.Waiting);
        view.Banner.Action!.Url!.ShouldContain("buildId=880277");
    }

    [Fact]
    public void PutPipelinesThatNeedYouFirstOnTheOverview()
    {
        var runs = new[] { Fixtures.Analysed(Fixtures.ReleasedRun), Fixtures.Analysed(Fixtures.WaitingRun) };
        var definitions = ExoRelease.AzureDevOps.PipelineJson.ParseDefinitions(Fixtures.Read("definitions.json"));

        var rows = WatchAnalysis.OrderOverview(definitions.Select(d => WatchAnalysis.Overview(d, runs, "main", null)));

        rows[0].DefinitionId.ShouldBe(2509);
        rows[0].StatusLine.ShouldBe("Waiting for approval to deploy to Prod");
        rows.Single(r => r.DefinitionId == 1409).StatusLine.ShouldBe("Passed");
    }

    [Theory]
    [InlineData("Contoso.Crews.Boarding - PR", "PR validation")]
    [InlineData("cargo-infra", "Infra")]
    [InlineData("cargo-nightly-bdd", "Scheduled")]
    [InlineData("Contoso.Crews.Boarding", "CI/CD")]
    public void NameTheKindOfPipeline(string name, string kind)
    {
        WatchAnalysis.KindOf(name).ShouldBe(kind);
    }

    internal sealed class FakeGit(Func<string, bool> contains, string subject = "A change") : IRepoGit
    {
        public Task<RepoLocation> LocateAsync(string path, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<string?> ResolveAsync(string root, string revision, CancellationToken cancellationToken) => Task.FromResult<string?>(revision);

        public Task<string?> SubjectAsync(string root, string commit, CancellationToken cancellationToken) => Task.FromResult<string?>(subject);

        public Task<Ancestry> IsAncestorAsync(string root, string commit, string later, CancellationToken cancellationToken) =>
            Task.FromResult(contains(later) ? Ancestry.Yes : Ancestry.No);
    }
}
