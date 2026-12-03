using ExoRelease.AzureDevOps;
using ExoRelease.UnitTests.Support;

namespace ExoRelease.UnitTests.AzureDevOps;

public sealed class PipelineJsonShould
{
    [Fact]
    public void ReadThePipelinesOfTheRepo()
    {
        var definitions = PipelineJson.ParseDefinitions(Fixtures.Read("definitions.json"));

        definitions.Count.ShouldBe(8);
        definitions.ShouldContain(d => d.Id == 1414 && d.Name == "Contoso.Crews.Boarding - PR");
        definitions.ShouldAllBe(d => d.Url.StartsWith("https://dev.azure.com/"));
    }

    [Fact]
    public void ReadTheRunsWithTheirCommitAndPullRequest()
    {
        var runs = Fixtures.Runs();

        var validation = runs.Single(r => r.Id == 884372);
        validation.PullRequestId.ShouldBe(101601);
        validation.Reason.ShouldBe("pullRequest");
        Fixtures.Run(Fixtures.ReleasedRun).SourceVersion.ShouldStartWith("d194a873");
        Fixtures.Run(Fixtures.WaitingRun).Completed.ShouldBeFalse();
    }

    [Fact]
    public void ReadWhichRunStartedARunThroughAPipelineTrigger()
    {
        var runs = PipelineJson.ParseRuns(Fixtures.Read("triggered-builds.json"));

        runs.Single(r => r.Id == 892484).TriggeredByRunId.ShouldBe(892482);
        runs.Single(r => r.Id == 892482).TriggeredByRunId.ShouldBe(892481);
        Fixtures.Runs().ShouldAllBe(r => r.TriggeredByRunId == null);
    }

    [Fact]
    public void ReadTheStagesChecksAndStepsOfARun()
    {
        var timeline = Fixtures.Timeline(Fixtures.FailedRun);

        timeline.Count(r => r.Type == "Stage").ShouldBe(9);
        timeline.ShouldContain(r => r.Type == "Task" && r.Result == "failed" && r.LogId == 147);
    }

    [Fact]
    public void ReadWhoCanApproveAWaitingDeployment()
    {
        var approval = Fixtures.Approvals()[0];

        approval.RunId.ShouldBe(886677);
        approval.Approvers.ShouldHaveSingleItem().ShouldContain("P_ADO_Build_Contributor");
    }

    [Fact]
    public void ReadALogSentAsJsonLines()
    {
        var lines = PipelineJson.ParseLog(Fixtures.Read("log-875035-147.json"));

        lines[^1].ShouldContain("Finishing: Run Service Tests");
    }

    [Fact]
    public void ReadALogSentAsText()
    {
        PipelineJson.ParseLog("one\r\ntwo").ShouldBe(["one", "two"]);
    }

    [Fact]
    public void BuildProjectAddressesWithTheApiVersionLast()
    {
        PipelineClient.ProjectUrl(Fixtures.Boarding, "build/definitions", "repositoryId=abc", "repositoryType=TfsGit").AbsoluteUri
            .ShouldBe("https://dev.azure.com/contoso/Contoso%20Engineering/_apis/build/definitions?repositoryId=abc&repositoryType=TfsGit&api-version=7.1");
    }
}
