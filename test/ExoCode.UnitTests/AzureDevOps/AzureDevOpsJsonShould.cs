using ExoCode.AzureDevOps;

namespace ExoCode.UnitTests.AzureDevOps;

public sealed class AzureDevOpsJsonShould
{
    private const string PullRequest110096 =
        "https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection/pullrequest/110096";

    private static readonly IReadOnlyList<AzureDevOpsIteration> EdgeIterations =
    [
        new(1, "source1", "common1"),
        new(2, "source2", "common2"),
        new(3, "source3", "common3"),
    ];

    [Fact]
    public void ReadThePullRequest_FromARecordedList()
    {
        // Act
        var pullRequest = AzureDevOpsJson.ParseNewestPullRequest(Fixtures.Read("pr-list-111709.json"), Fixtures.Inspection);

        // Assert
        pullRequest.ShouldNotBeNull();
        pullRequest.Id.ShouldBe(111709);
        pullRequest.Title.ShouldBe("Cleanup: Remove the Application project and call Result extensions as extensions");
        pullRequest.Url.ShouldBe(
            "https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection/pullrequest/111709");
        pullRequest.IsDraft.ShouldBeFalse();
        pullRequest.Description.ShouldNotBeNullOrWhiteSpace();
        pullRequest.SourceRefName.ShouldBe("refs/heads/254427-remove-application-project");
        pullRequest.TargetRefName.ShouldBe("refs/heads/253898-aggregate-subdomain-components");
        pullRequest.CreatedBy.ShouldBe("Marc Talary");
    }

    [Fact]
    public void PickTheNewestPullRequest_WhenTheBranchHasSeveral()
    {
        // Act
        var pullRequest = AzureDevOpsJson.ParseNewestPullRequest(Fixtures.Read("pr-list-several.json"), Fixtures.Inspection);

        // Assert
        pullRequest.ShouldNotBeNull();
        pullRequest.Id.ShouldBe(111750);
        pullRequest.IsDraft.ShouldBeTrue();
    }

    [Fact]
    public void ReturnNoPullRequest_WhenTheListIsEmpty()
    {
        // Act
        var pullRequest = AzureDevOpsJson.ParseNewestPullRequest(Fixtures.Read("pr-list-empty.json"), Fixtures.Inspection);

        // Assert
        pullRequest.ShouldBeNull();
    }

    [Fact]
    public void ReadEveryIteration_OldestFirst()
    {
        // Act
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-111709.json"));

        // Assert
        iterations.Select(iteration => iteration.Id).ShouldBe([1, 2, 3]);
        iterations[^1].ShouldBe(new AzureDevOpsIteration(
            3, "640c063a923937c0a19f83efb9ea123d8222deaf", iterations[^1].CommonCommit));
        iterations[^1].CommonCommit.ShouldStartWith("4aa278d8");
    }

    [Fact]
    public void LeaveOutAutomaticThreads_WhenThePullRequestOnlyHasPushEntries()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-111709.json"));

        // Act
        var threads = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-111709.json"), iterations, "https://pr");

        // Assert
        threads.ShouldBeEmpty();
    }

    [Fact]
    public void KeepOnlyTheCommentThreads_WhenThePullRequestMixesThemWithVotesPushesAndPolicies()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var threads = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096);

        // Assert
        threads.Select(thread => thread.Id).ShouldBe(
            [1010665, 1010666, 1010667, 1010668, 1010669, 1010670, 1010671, 1010672, 1014965, 1015017, 1015063]);
    }

    [Fact]
    public void PlaceATrackedThread_OnTheLatestIteration()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var thread = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096)
            .Single(thread => thread.Id == 1014965);

        // Assert
        thread.File.ShouldBe("src/Contoso.Cargo.Inspection.AsbSubscriber/Features/Dispatcher/DomainToApplicationEventBatchMapper.cs");
        thread.Side.ShouldBe(AzureDevOpsSide.Head);
        thread.StartLine.ShouldBe(59);
        thread.EndLine.ShouldBe(59);
        thread.Iteration.ShouldBe(13);
        thread.Commit.ShouldBe(iterations.Single(iteration => iteration.Id == 13).SourceCommit);
        thread.Status.ShouldBe(AzureDevOpsThreadStatus.Fixed);
        thread.Url.ShouldBe($"{PullRequest110096}?discussionId=1014965");
    }

    [Fact]
    public void PlaceAThreadAzureDevOpsCouldNotTrack_OnTheIterationItWasWrittenOn()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var thread = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096)
            .Single(thread => thread.Id == 1010666);

        // Assert
        thread.File.ShouldBe("src/Contoso.Cargo.Inspection.Domain/CargoApplicationAggregate.cs");
        thread.StartLine.ShouldBe(314);
        thread.Iteration.ShouldBe(1);
        thread.Commit.ShouldBe(iterations.Single(iteration => iteration.Id == 1).SourceCommit);
        thread.Commit.ShouldStartWith("bb3532c4");
    }

    [Fact]
    public void PlaceAnUntrackedThread_OnTheIterationItWasWrittenOn()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var thread = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096-untracked.json"), iterations, PullRequest110096)
            .Single(thread => thread.Id == 1015063);

        // Assert
        thread.StartLine.ShouldBe(35);
        thread.EndLine.ShouldBe(49);
        thread.Iteration.ShouldBe(9);
        thread.Commit.ShouldBe(iterations.Single(iteration => iteration.Id == 9).SourceCommit);
    }

    [Fact]
    public void ReadAMultiLineThread_FromItsTrackedRange()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var thread = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096)
            .Single(thread => thread.Id == 1015063);

        // Assert
        thread.StartLine.ShouldBe(35);
        thread.EndLine.ShouldBe(43);
        thread.Iteration.ShouldBe(13);
    }

    [Fact]
    public void KeepRepliesInPublishedOrder_WithTheirAuthorsAndBotFlags()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var thread = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096)
            .Single(thread => thread.Id == 1010670);

        // Assert
        thread.Status.ShouldBe(AzureDevOpsThreadStatus.Closed);
        thread.Comments.Select(comment => (comment.Id, comment.Author, comment.IsBot)).ShouldBe(
        [
            (1, "Project Collection Build Service (contoso)", true),
            (2, "Marc Talary", false),
            (3, "Project Collection Build Service (contoso)", true),
        ]);
        thread.Comments[0].Body.ShouldStartWith("\U0001F7E1 **Important**");
        thread.Comments[0].PublishedAt.ShouldBe(DateTimeOffset.Parse("2026-10-08T18:07:12.607Z"));
    }

    [Fact]
    public void ListAThreadWithoutAFile_AsOverview()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var thread = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096)
            .Single(thread => thread.Id == 1010665);

        // Assert
        thread.File.ShouldBeNull();
        thread.Side.ShouldBeNull();
        thread.StartLine.ShouldBeNull();
        thread.Commit.ShouldBeNull();
        thread.Comments.Count.ShouldBe(3);
    }

    [Fact]
    public void PlaceALeftSideThread_OnTheCommonCommit()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2002);

        // Assert
        thread.File.ShouldBe("src/Bar.cs");
        thread.Side.ShouldBe(AzureDevOpsSide.Base);
        thread.StartLine.ShouldBe(20);
        thread.EndLine.ShouldBe(22);
        thread.Commit.ShouldBe("common2");
        thread.Iteration.ShouldBe(2);
    }

    [Fact]
    public void PlaceALeftSideThread_OnTheEarlierPush_WhenItWasWrittenOnAnIterationToIterationDiff()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2003);

        // Assert
        thread.Side.ShouldBe(AzureDevOpsSide.Base);
        thread.StartLine.ShouldBe(7);
        thread.EndLine.ShouldBe(7);
        thread.Commit.ShouldBe("source1");
    }

    [Fact]
    public void ListAThreadOnAWholeFile_AsOverviewWithItsFile()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2004);

        // Assert
        thread.File.ShouldBe("docs/Readme.md");
        thread.Side.ShouldBeNull();
        thread.StartLine.ShouldBeNull();
        thread.Commit.ShouldBe("source3");
    }

    [Fact]
    public void DefaultTheEndLineToTheStartLine_WhenTheEndIsMissing()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2006);

        // Assert
        thread.Side.ShouldBe(AzureDevOpsSide.Head);
        thread.StartLine.ShouldBe(108);
        thread.EndLine.ShouldBe(108);
        thread.Commit.ShouldBe("source3");
    }

    [Fact]
    public void LeaveOutDeletedComments_AndOrderTheRestByPublishedDate()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2006);

        // Assert
        thread.Comments.Select(comment => comment.Body).ShouldBe(["Third, published first", "First"]);
    }

    [Fact]
    public void LeaveOutDeletedThreads_AndThreadsWithoutALiveTextComment()
    {
        // Act
        var ids = ParseEdgeCases().Select(thread => thread.Id).ToList();

        // Assert
        ids.ShouldBe([2001, 2002, 2003, 2004, 2006, 2008, 2009]);
    }

    [Fact]
    public void KeepOnlyTextComments_WhenAThreadMixesCommentTypes()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2008);

        // Assert
        thread.Comments.Select(comment => comment.Body).ShouldBe(["Status Azure DevOps added later"]);
    }

    [Fact]
    public void FallBackToTheLatestIteration_WhenTheThreadNamesAnUnknownIteration()
    {
        // Act
        var thread = ParseEdgeCases().Single(thread => thread.Id == 2009);

        // Assert
        thread.Commit.ShouldBe("source3");
        thread.Iteration.ShouldBe(3);
        thread.StartLine.ShouldBe(5);
        thread.EndLine.ShouldBe(9);
    }

    [Fact]
    public void MapEveryStatus_FromTheRecordedThreads()
    {
        // Act
        var statuses = ParseEdgeCases().ToDictionary(thread => thread.Id, thread => thread.Status);

        // Assert
        statuses[2001].ShouldBe(AzureDevOpsThreadStatus.Active);
        statuses[2002].ShouldBe(AzureDevOpsThreadStatus.WontFix);
        statuses[2003].ShouldBe(AzureDevOpsThreadStatus.ByDesign);
        statuses[2004].ShouldBe(AzureDevOpsThreadStatus.Pending);
        statuses[2006].ShouldBe(AzureDevOpsThreadStatus.Closed);
        statuses[2008].ShouldBe(AzureDevOpsThreadStatus.Unknown);
        statuses[2009].ShouldBe(AzureDevOpsThreadStatus.Fixed);
    }

    [Theory]
    [InlineData("active", AzureDevOpsThreadStatus.Active, "active")]
    [InlineData("fixed", AzureDevOpsThreadStatus.Fixed, "fixed")]
    [InlineData("wontFix", AzureDevOpsThreadStatus.WontFix, "wontFix")]
    [InlineData("closed", AzureDevOpsThreadStatus.Closed, "closed")]
    [InlineData("byDesign", AzureDevOpsThreadStatus.ByDesign, "byDesign")]
    [InlineData("pending", AzureDevOpsThreadStatus.Pending, "pending")]
    [InlineData("unknown", AzureDevOpsThreadStatus.Unknown, "unknown")]
    [InlineData(null, AzureDevOpsThreadStatus.Unknown, "unknown")]
    public void MapAStatus_ToItsContractValue(string? status, AzureDevOpsThreadStatus expected, string contractValue)
    {
        // Act
        var result = AzureDevOpsJson.ParseStatus(status);

        // Assert
        result.ShouldBe(expected);
        result.ToContractValue().ShouldBe(contractValue);
    }

    [Theory]
    [InlineData("svc.ZGQ2YmI0NjgtOTJjZC00ZWZlLWFkMGMtNWFjMWM2YjQwNzEwOkJ1aWxkOjk0MmUxOGQ5", "", "Project Collection Build Service (contoso)", true)]
    [InlineData("s2s.MDAwMDAwMDAtMDAwMC04ODg4LTgwMDAtMDAwMDAwMDAwMDAw", "", "Microsoft.VisualStudio.Services.TFS", true)]
    [InlineData("aad.NWRlZjM1ZGYtNjQ2Mi03Yzk5LWFhNzAtZjgzNTI0YzI0YWNh", "person.two@example.com", "Alex Reviewer", false)]
    [InlineData("aad.CCCC", "renovate@example.com", "renovate[bot]", true)]
    [InlineData("aad.DDDD", "builder@example.com", "Team Build Service", true)]
    [InlineData("aad.EEEE", null, "Someone Without A Unique Name", true)]
    [InlineData(null, "person.one@example.com", "Marc Talary", false)]
    public void DetectBots_FromTheRecordedAuthors(string? descriptor, string? uniqueName, string displayName, bool isBot)
    {
        // Act
        var result = AzureDevOpsJson.IsBot(descriptor, uniqueName, displayName);

        // Assert
        result.ShouldBe(isBot);
    }

    [Fact]
    public void FlagTheBuildServiceAsABot_InTheRecordedThreads()
    {
        // Arrange
        var iterations = AzureDevOpsJson.ParseIterations(Fixtures.Read("iterations-110096.json"));

        // Act
        var authors = AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-110096.json"), iterations, PullRequest110096)
            .SelectMany(thread => thread.Comments)
            .Select(comment => (comment.Author, comment.IsBot))
            .Distinct()
            .OrderBy(author => author.Author)
            .ToList();

        // Assert
        authors.ShouldBe(
        [
            ("Alex Reviewer", false),
            ("Marc Talary", false),
            ("Project Collection Build Service (contoso)", true),
        ]);
    }

    [Fact]
    public void ReportAnError_WhenTheOutputIsNotJson()
    {
        // Act
        var exception = Should.Throw<AzureDevOpsException>(() => AzureDevOpsJson.ParseIterations("Unable to encode"));

        // Assert
        exception.State.ShouldBe(AzureDevOpsState.Error);
    }

    [Fact]
    public void SpellEveryStateAsTheContractDoes()
    {
        // Act
        var values = Enum.GetValues<AzureDevOpsState>().Select(state => state.ToContractValue());

        // Assert
        values.ShouldBe(["ok", "not-azure-devops", "az-missing", "extension-missing", "not-logged-in", "no-pull-request", "error"]);
    }

    private static IReadOnlyList<AzureDevOpsThread> ParseEdgeCases() =>
        AzureDevOpsJson.ParseThreads(Fixtures.Read("threads-edge-cases.json"), EdgeIterations, "https://pr");
}
