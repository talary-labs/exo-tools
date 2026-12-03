using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using Exo.Platform.AzureDevOps;
using NSubstitute;

namespace Exo.Platform.UnitTests.AzureDevOps;

public sealed class AzCliCredentialsShould
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-10-16T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

    private readonly IAzRunner az = Substitute.For<IAzRunner>();
    private readonly FakeTimeProvider time = new(Now);
    private readonly Dictionary<string, string> environment = [];
    private int tokenRequests;

    public AzCliCredentialsShould() => Token("first", Now.AddHours(1));

    [Fact]
    public async Task AskAzForAnAzureDevOpsToken_WithReadOnlyArguments()
    {
        var header = await Credentials().GetAsync(renew: false, Ct);

        header.ShouldBe(new AuthenticationHeaderValue("Bearer", "first"));
        await az.Received(1).RunAsync(
            Arg.Is<IReadOnlyList<string>>(arguments =>
                arguments.SequenceEqual(new[] { "account", "get-access-token", "--resource", AzCliCredentials.Resource })
                && AzCommandGuard.IsReadOnly(arguments)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReuseTheToken_UntilShortlyBeforeItExpires()
    {
        var credentials = Credentials();
        await credentials.GetAsync(renew: false, Ct);

        time.Advance(TimeSpan.FromMinutes(50));
        await credentials.GetAsync(renew: false, Ct);
        tokenRequests.ShouldBe(1);

        Token("second", Now.AddHours(2));
        time.Advance(TimeSpan.FromMinutes(6));
        (await credentials.GetAsync(renew: false, Ct)).Parameter.ShouldBe("second");
        tokenRequests.ShouldBe(2);
    }

    [Fact]
    public async Task AskAgain_WhenTheCallerRenews()
    {
        var credentials = Credentials();
        await credentials.GetAsync(renew: false, Ct);
        Token("second", Now.AddHours(1));

        (await credentials.GetAsync(renew: true, Ct)).Parameter.ShouldBe("second");
    }

    [Fact]
    public async Task UseThePersonalAccessToken_WhenItIsSet()
    {
        environment[AzCliCredentials.PatVariable] = "secret";

        var header = await Credentials().GetAsync(renew: false, Ct);

        header.Scheme.ShouldBe("Basic");
        Encoding.ASCII.GetString(Convert.FromBase64String(header.Parameter!)).ShouldBe(":secret");
        tokenRequests.ShouldBe(0);
    }

    [Fact]
    public async Task SayToLogIn_WhenAzIsNotLoggedIn()
    {
        az.RunAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(new AzResult(1, "", "ERROR: Please run 'az login' to setup account."));

        var exception = await Should.ThrowAsync<AzureDevOpsException>(() => Credentials().GetAsync(renew: false, Ct));

        exception.State.ShouldBe(AzureDevOpsState.NotLoggedIn);
    }

    [Fact]
    public async Task ReadTheOlderExpiryField_WhenTheNewerOneIsMissing()
    {
        az.RunAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                tokenRequests++;
                return new AzResult(0, """{"accessToken": "old", "expiresOn": "2026-10-17 11:00:00.000000"}""", "");
            });
        var credentials = Credentials();

        await credentials.GetAsync(renew: false, Ct);
        await credentials.GetAsync(renew: false, Ct);

        tokenRequests.ShouldBe(1);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AzCliCredentials Credentials() => new(az, time, name => environment.GetValueOrDefault(name));

    private void Token(string token, DateTimeOffset expiresOn) =>
        az.RunAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                tokenRequests++;
                return new AzResult(0, $$"""{"accessToken": "{{token}}", "expires_on": {{expiresOn.ToUnixTimeSeconds()}}}""", "");
            });
}

public sealed class AzureDevOpsWebApiShould
{
    private static readonly Uri Url = new("https://dev.azure.com/org/project/_apis/git/repositories/repo/pullrequests?api-version=7.1");

    private readonly IAzureDevOpsCredentials credentials = Substitute.For<IAzureDevOpsCredentials>();
    private readonly Handler handler = new();

    public AzureDevOpsWebApiShould()
    {
        credentials.GetAsync(false, Arg.Any<CancellationToken>()).Returns(new AuthenticationHeaderValue("Bearer", "old"));
        credentials.GetAsync(true, Arg.Any<CancellationToken>()).Returns(new AuthenticationHeaderValue("Bearer", "new"));
    }

    [Fact]
    public async Task GetTheAddress_WithTheTokenAndReturnTheBody()
    {
        handler.Answers.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"value": []}""") });

        var body = await Api().GetAsync(Url, Ct);

        body.ShouldBe("""{"value": []}""");
        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Url.ShouldBe(Url);
        request.Authorization.ShouldBe("Bearer old");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NonAuthoritativeInformation)]
    public async Task RetryOnceWithANewToken_WhenAzureDevOpsRefusesTheToken(HttpStatusCode refusal)
    {
        handler.Answers.Enqueue(new HttpResponseMessage(refusal));
        handler.Answers.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });

        await Api().GetAsync(Url, Ct);

        handler.Requests.Select(request => request.Authorization).ShouldBe(["Bearer old", "Bearer new"]);
    }

    [Fact]
    public async Task SayToLogIn_WhenTheNewTokenIsRefusedToo()
    {
        handler.Answers.Enqueue(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        handler.Answers.Enqueue(new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var exception = await Should.ThrowAsync<AzureDevOpsException>(() => Api().GetAsync(Url, Ct));

        exception.State.ShouldBe(AzureDevOpsState.NotLoggedIn);
        exception.Message.ShouldBe("Run az login to read from Azure DevOps.");
    }

    [Fact]
    public async Task ReportAzureDevOpsMessage_WhenTheCallFails()
    {
        handler.Answers.Enqueue(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("""{"message": "TF401019: The Git repository with name or identifier repo does not exist."}"""),
        });

        var exception = await Should.ThrowAsync<AzureDevOpsException>(() => Api().GetAsync(Url, Ct));

        exception.State.ShouldBe(AzureDevOpsState.Error);
        exception.Message.ShouldBe("Azure DevOps answered 404: TF401019: The Git repository with name or identifier repo does not exist.");
    }

    [Fact]
    public async Task ReportAnError_WhenAzureDevOpsCannotBeReached()
    {
        handler.Failure = new HttpRequestException("No such host is known.");

        var exception = await Should.ThrowAsync<AzureDevOpsException>(() => Api().GetAsync(Url, Ct));

        exception.State.ShouldBe(AzureDevOpsState.Error);
        exception.Message.ShouldBe("Could not reach Azure DevOps: No such host is known.");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AzureDevOpsWebApi Api() => new(credentials, new HttpClient(handler));

    private sealed record SentRequest(HttpMethod Method, Uri? Url, string? Authorization);

    private sealed class Handler : HttpMessageHandler
    {
        public Queue<HttpResponseMessage> Answers { get; } = new();

        public List<SentRequest> Requests { get; } = [];

        public Exception? Failure { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new SentRequest(request.Method, request.RequestUri, request.Headers.Authorization?.ToString()));
            return Failure is not null ? Task.FromException<HttpResponseMessage>(Failure) : Task.FromResult(Answers.Dequeue());
        }
    }
}
