using Microsoft.Extensions.DependencyInjection;
using ExoCode.AzureDevOps;
using ExoCode.Git;
using ExoCode.UnitTests.Support;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace ExoCode.UnitTests.AzureDevOps;

public sealed class AzureDevOpsReaderShould : IDisposable
{
    private const string Origin =
        "https://contoso@dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection";

    private const string Branch = "253147-launch-terms-design";

    private readonly TempFolder temp = new();
    private readonly IAzureDevOpsWebApi api = Substitute.For<IAzureDevOpsWebApi>();
    private readonly List<Uri> calls = [];

    public AzureDevOpsReaderShould()
    {
        api.GetAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Throws(new AzureDevOpsException(AzureDevOpsState.Error, "unexpected call"));
        api.When(web => web.GetAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>()))
            .Do(call => calls.Add(call.Arg<Uri>()));
    }

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task ReadThePullRequestAndItsThreads_WhenTheBranchHasAnActivePullRequest()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json").Replace("111709", "110096"));
        Answer(Iterations, Fixtures.Read("iterations-110096.json"));
        Answer(Threads, Fixtures.Read("threads-110096.json"));

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.Ok);
        result.Message.ShouldBeNull();
        result.Repository.ShouldBe(Fixtures.Inspection);
        result.PullRequest.ShouldNotBeNull().Id.ShouldBe(110096);
        result.Iteration.ShouldNotBeNull().Id.ShouldBe(13);
        result.Iteration.SourceCommit.ShouldStartWith("099c6f01");
        result.Threads.Count.ShouldBe(11);
    }

    [Fact]
    public async Task GetTheThreeWebApiAddresses_InOrder()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json"));
        Answer(Iterations, Fixtures.Read("iterations-111709.json"));
        Answer(Threads, Fixtures.Read("threads-111709.json"));

        // Act
        await Reader().ReadAsync(repo, "254427-remove-application-project", TestContext.Current.CancellationToken);

        // Assert
        const string repository = "https://dev.azure.com/contoso/Contoso%20Engineering/_apis/git/repositories/Contoso.Cargo.Inspection";
        calls.Select(url => url.AbsoluteUri).ShouldBe(
        [
            $"{repository}/pullrequests?searchCriteria.sourceRefName=refs%2Fheads%2F254427-remove-application-project"
                + "&searchCriteria.status=active&$top=10&api-version=7.1",
            "https://dev.azure.com/contoso/_apis/connectionData",
            $"{repository}/pullRequests/111709/iterations?api-version=7.1",
            $"{repository}/pullRequests/111709/threads?$iteration=3&$baseIteration=0&api-version=7.1",
        ]);
    }

    [Theory]
    [InlineData(Author, true)]
    [InlineData("11111111-2222-3333-4444-555555555555", false)]
    public async Task SayWhetherTheSignedInUserOpenedThePullRequest(string signedIn, bool expected)
    {
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json"));
        Answer(ConnectionData, $$"""{ "authenticatedUser": { "id": "{{signedIn}}" } }""");

        var result = await Reader().FindPullRequestAsync(repo, Branch, TestContext.Current.CancellationToken);

        result.PullRequest.ShouldNotBeNull().CreatedByMe.ShouldBe(expected);
    }

    [Fact]
    public async Task LeaveTheAuthorUnknown_WhenTheSignedInUserCannotBeRead()
    {
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json"));
        Fail(ConnectionData, AzureDevOpsState.Error);

        var result = await Reader().FindPullRequestAsync(repo, Branch, TestContext.Current.CancellationToken);

        result.State.ShouldBe(AzureDevOpsState.Ok);
        result.PullRequest.ShouldNotBeNull().CreatedByMe.ShouldBeNull();
    }

    [Fact]
    public async Task ReadTheSignedInUserOncePerOrganization()
    {
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json"));
        Answer(ConnectionData, $$"""{ "authenticatedUser": { "id": "{{Author}}" } }""");
        var reader = Reader();

        await reader.FindPullRequestAsync(repo, Branch, TestContext.Current.CancellationToken);
        await reader.FindPullRequestAsync(repo, Branch, TestContext.Current.CancellationToken);

        calls.Count(url => url.AbsolutePath.EndsWith(ConnectionData, StringComparison.Ordinal)).ShouldBe(1);
    }

    [Theory]
    [InlineData("https://github.com/contoso/Repo.git")]
    [InlineData(null)]
    public async Task ReportNotAzureDevOps_WithoutCallingAzureDevOps_WhenOriginIsElsewhereOrMissing(string? origin)
    {
        // Arrange
        var repo = RepoWithOrigin(origin);

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.NotAzureDevOps);
        result.PullRequest.ShouldBeNull();
        calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReportNoPullRequest_WhenTheBranchHasNoActivePullRequest()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-empty.json"));

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.NoPullRequest);
        result.PullRequest.ShouldBeNull();
        result.Threads.ShouldBeEmpty();
        calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ReportAzMissing_WhenAzCannotBeFound()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        api.GetAsync(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Throws(new AzureDevOpsException(AzureDevOpsState.AzMissing, "Install the Azure CLI to read from Azure DevOps."));

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.AzMissing);
        result.Message.ShouldBe("Install the Azure CLI to read from Azure DevOps.");
    }

    [Theory]
    [InlineData(AzureDevOpsState.NotLoggedIn)]
    [InlineData(AzureDevOpsState.Error)]
    public async Task ReportTheFailure_WhenFindingThePullRequestFails(AzureDevOpsState expected)
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Fail(PullRequests, expected);

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(expected);
        result.Message.ShouldNotBeNullOrWhiteSpace();
        result.PullRequest.ShouldBeNull();
    }

    [Fact]
    public async Task KeepThePullRequestAndIteration_WhenReadingThreadsFails()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json"));
        Answer(Iterations, Fixtures.Read("iterations-111709.json"));
        Fail(Threads, AzureDevOpsState.NotLoggedIn);

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.NotLoggedIn);
        result.PullRequest.ShouldNotBeNull().Id.ShouldBe(111709);
        result.Iteration.ShouldNotBeNull().Id.ShouldBe(3);
        result.Threads.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReportAnError_WhenThePullRequestHasNoIterations()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, Fixtures.Read("pr-list-111709.json"));
        Answer(Iterations, """{ "count": 0, "value": [] }""");

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.Error);
        result.PullRequest.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReportAnError_WhenAzureDevOpsReturnsJsonOfAnotherShape()
    {
        // Arrange
        var repo = RepoWithOrigin(Origin);
        Answer(PullRequests, """{ "unexpected": true }""");

        // Act
        var result = await Reader().ReadAsync(repo, Branch, TestContext.Current.CancellationToken);

        // Assert
        result.State.ShouldBe(AzureDevOpsState.Error);
    }

    [Fact]
    public void RegisterTheReader_InTheServiceCollection()
    {
        // Arrange
        using var provider = new ServiceCollection().AddAzureDevOps().BuildServiceProvider();

        // Act
        var reader = provider.GetService<IAzureDevOpsReader>();

        // Assert
        reader.ShouldBeOfType<AzureDevOpsReader>();
    }

    private const string PullRequests = "/pullrequests";

    private const string Iterations = "/iterations";

    private const string Threads = "/threads";

    private const string ConnectionData = "/connectionData";

    private const string Author = "4305c4ed-3ad4-6332-b81e-71e74889ed2a";

    private AzureDevOpsReader Reader() => new(new GitRunner(), new AzureDevOpsClient(api));

    private string RepoWithOrigin(string? origin)
    {
        var repo = TestRepo.Init(temp.Combine("repo"));
        if (origin is not null)
        {
            repo.Git("remote", "add", "origin", origin);
        }

        return repo.Root;
    }

    private void Answer(string path, string json) =>
        api.GetAsync(Arg.Is<Uri>(url => url.AbsolutePath.EndsWith(path, StringComparison.Ordinal)), Arg.Any<CancellationToken>())
            .Returns(json);

    private void Fail(string path, AzureDevOpsState state) =>
        api.GetAsync(Arg.Is<Uri>(url => url.AbsolutePath.EndsWith(path, StringComparison.Ordinal)), Arg.Any<CancellationToken>())
            .Throws(new AzureDevOpsException(state, $"{state} for the test"));
}
