using ExoRelease.AzureDevOps;
using ExoRelease.Release;
using ExoRelease.UnitTests.Support;

namespace ExoRelease.UnitTests.Release;

public sealed class StageAnalysisShould
{
    [Fact]
    public void ShowEveryStageOfARunInOrder()
    {
        var stages = Fixtures.Analysed(Fixtures.ReleasedRun).Stages;

        stages.Select(s => s.Id).ShouldBe([
            "Build", "DevelopmentDeployment", "SecurityScan", "DevelopmentServiceTests", "StagingDeployment",
            "StagingServiceTests", "ProductionDeployment", "ProductionServiceTests", "ProductionDeploymentCatalogNotification",
        ]);
        stages.ShouldAllBe(s => s.State == StageState.Passed);
    }

    [Fact]
    public void PutStagesThatStartedTogetherInOneColumn()
    {
        var stages = Fixtures.Analysed(Fixtures.ReleasedRun).Stages;

        stages.Single(s => s.Id == "SecurityScan").Column.ShouldBe(stages.Single(s => s.Id == "DevelopmentDeployment").Column);
        stages.Single(s => s.Id == "DevelopmentServiceTests").Column.ShouldBeGreaterThan(stages.Single(s => s.Id == "SecurityScan").Column);
    }

    [Theory]
    [InlineData("DevelopmentDeployment", "Development Deployment", "dev", true)]
    [InlineData("StagingServiceTests", "Staging Service Tests", "stg", false)]
    [InlineData("ProductionDeployment", "Production App Config Deployment", "prd", true)]
    [InlineData("PreProdDeploy", "Pre-prod deploy", "stg", true)]
    [InlineData("SecurityScan", "Azure Devops Advanced Security Scan", null, false)]
    [InlineData("Build", "Build", null, false)]
    public void FindTheEnvironmentOfAStage(string identifier, string name, string? environment, bool deploys)
    {
        StageAnalysis.EnvironmentOf(identifier, name).ShouldBe(environment);
        (environment is not null && StageAnalysis.DeploysTo(identifier, name)).ShouldBe(deploys);
    }

    [Fact]
    public void ShowAFailedStageAndTheStagesItSkipped()
    {
        var stages = Fixtures.Analysed(Fixtures.FailedRun).Stages;

        stages.Single(s => s.Id == "StagingServiceTests").State.ShouldBe(StageState.Failed);
        stages.Single(s => s.Id == "ProductionDeployment").State.ShouldBe(StageState.NotRun);
    }

    [Fact]
    public void ShowAStageWaitingForApproval_WithWhenTheWaitStarted()
    {
        var run = Fixtures.Run(Fixtures.WaitingRun);
        var stages = StageAnalysis.Stages(run, Fixtures.Timeline(run.Id), [], new Dictionary<string, TimeSpan>(), DateTimeOffset.UtcNow);

        var production = stages.Single(s => s.Id == "ProductionDeployment");
        production.State.ShouldBe(StageState.Waiting);
        production.WaitingSince.ShouldNotBeNull();
        production.IsEnvironment.ShouldBeTrue();
    }

    [Fact]
    public void ShowARunningStageAsStuck_WhenItRunsThreeTimesLongerThanUsual()
    {
        var started = DateTimeOffset.Parse("2026-10-26T10:00:00Z");
        var run = Fixtures.Run(Fixtures.WaitingRun) with { Status = "inProgress" };
        TimelineRecord[] timeline = [new("s1", null, "Stage", "Deploy to Dev", "DevDeploy", "inProgress", null, 1, started, null, null)];
        var usual = new Dictionary<string, TimeSpan> { ["DevDeploy"] = TimeSpan.FromMinutes(10) };

        StageAnalysis.Stages(run, timeline, [], usual, started.AddMinutes(20)).Single().State.ShouldBe(StageState.Running);
        StageAnalysis.Stages(run, timeline, [], usual, started.AddMinutes(31)).Single().State.ShouldBe(StageState.Stuck);
    }

    [Fact]
    public void LearnHowLongEachStageUsuallyTakes()
    {
        var usual = StageAnalysis.UsualLengths([Fixtures.Timeline(Fixtures.ReleasedRun), Fixtures.Timeline(Fixtures.FailedRun)]);

        usual.ShouldContainKey("Build");
        usual.ShouldNotContainKey("StagingServiceTests_never");
    }
}
