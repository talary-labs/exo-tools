using System.Net;
using System.Text;
using Exo.Platform.Azure;
using ExoInvestigate.Kql;
using ExoInvestigate.UnitTests.Support;
using NSubstitute;

namespace ExoInvestigate.UnitTests.Kql;

public sealed class KqlClientShould
{
    private static readonly KqlTarget Staging = new(Routes.LogAnalytics, "77777777-7777-4777-8777-777777777777");
    private readonly IAzureTokens tokens = Substitute.For<IAzureTokens>();
    private readonly FakeHandler handler = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public KqlClientShould() =>
        tokens.GetAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(call => call.ArgAt<bool>(1) ? "new-token" : "token");

    private KqlClient Client() => new(tokens, new HttpClient(handler));

    [Fact]
    public void ReadTheColumnsAndRowsLogAnalyticsReturns()
    {
        var table = Fixtures.Table(Fixtures.Events);

        table.Columns.Select(c => c.Name).ShouldBe(["TimeGenerated", "AppRoleName", "Name", "AppVersion"]);
        table.Columns[0].Type.ShouldBe("datetime");
        table.Rows.Count.ShouldBe(196);
    }

    [Fact]
    public void ReadTheMostSpecificMessageOfAnError() =>
        KqlClient.ErrorText(Fixtures.Read(Fixtures.Error))!.ShouldContain("Failed to resolve column or scalar expression named 'NoSuchColumn'");

    [Fact]
    public void SayAResultIsPartial_WhenLogAnalyticsAnswersWithRowsAndAnError()
    {
        var table = KqlClient.ParseTables("""
            {"tables":[{"name":"PrimaryResult","columns":[{"name":"n","type":"long"}],"rows":[[1]]}],
             "error":{"message":"Response contained partial results","code":"PartialError","innererror":{"message":"Query result set has exceeded the internal data size limit 64 MB"}}}
            """);

        table.Rows.Count.ShouldBe(1);
        table.Partial.ShouldNotBeNull().ShouldContain("64 MB");
    }

    [Fact]
    public void SayAResultIsPartial_WhenAdxReportsALimitInItsStatus()
    {
        var table = KqlClient.ParseAdx("""
            {"Tables":[
              {"TableName":"Table_0","Columns":[{"ColumnName":"n","ColumnType":"long"}],"Rows":[[1]]},
              {"TableName":"Table_1","Columns":[{"ColumnName":"Severity","ColumnType":"int"},{"ColumnName":"StatusDescription","ColumnType":"string"}],
               "Rows":[[2,"Query result set has exceeded the internal record count limit 500000"]]}]}
            """);

        table.Partial.ShouldNotBeNull().ShouldContain("exceeded");
    }

    [Fact]
    public void ReadAdxErrorText() =>
        KqlClient.ErrorText("""{"error":{"code":"BadRequest","message":"Request is invalid and cannot be executed.","@message":"Syntax error: Query could not be parsed"}}""")!
            .ShouldContain("Syntax error");

    [Fact]
    public void ReadTheFirstTableOfAnAdxAnswer()
    {
        var table = KqlClient.ParseAdx("""
            {"Tables":[{"TableName":"Table_0","Columns":[{"ColumnName":"Name","DataType":"String","ColumnType":"string"},{"ColumnName":"n","DataType":"Int64","ColumnType":"long"}],"Rows":[["Started",3]]}]}
            """);

        table.Columns.ShouldBe([new KqlColumn("Name", "string"), new KqlColumn("n", "long")]);
        KqlTable.Text(table.Rows[0][0]).ShouldBe("Started");
    }

    [Fact]
    public async Task PostTheCappedQueryAndTheTimespanToTheWorkspace()
    {
        handler.Answer = _ => Ok(Fixtures.Read(Fixtures.TimeChart));

        var table = await Client().RunAsync(Staging, KqlQuery.Prepare("AppRequests | where TimeGenerated > ago(6h)", 100), "PT7H", Ct);

        table.Rows.Count.ShouldBe(13);
        var request = handler.Requests.Single();
        request.Url.ShouldBe("https://api.loganalytics.io/v1/workspaces/77777777-7777-4777-8777-777777777777/query");
        request.Body.ShouldContain("| take 101");
        request.Body.ShouldContain("\"timespan\":\"PT7H\"");
        request.Authorization.ShouldBe("Bearer token");
    }

    [Fact]
    public async Task StopWithoutRetrying_WhenTheStoreSaysTooManyRequests()
    {
        handler.Answer = _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("{}") };

        var failed = await Should.ThrowAsync<KqlFailedException>(() => Client().RunAsync(Staging, KqlQuery.Prepare("AppEvents | where TimeGenerated > ago(1h)"), null, Ct));

        failed.Throttled.ShouldBeTrue();
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AskForANewTokenOnce_WhenTheStoreRefusesTheOldOne()
    {
        handler.Answer = request => request.Headers.Authorization!.Parameter == "token"
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : Ok(Fixtures.Read(Fixtures.TimeChart));

        await Client().RunAsync(Staging, KqlQuery.Prepare("AppEvents | where TimeGenerated > ago(1h)"), null, Ct);

        handler.Requests.Select(r => r.Authorization).ShouldBe(["Bearer token", "Bearer new-token"]);
    }

    [Fact]
    public async Task SayWhatTheStoreRefused()
    {
        handler.Answer = _ => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(Fixtures.Read(Fixtures.Error)) };

        var failed = await Should.ThrowAsync<KqlFailedException>(() => Client().RunAsync(Staging, KqlQuery.Prepare("AppEvents | where TimeGenerated > ago(1h)"), null, Ct));

        failed.Message.ShouldContain("NoSuchColumn");
    }

    [Fact]
    public async Task FindAnAppInsightsComponentsAppId_FromItsSubscriptionName()
    {
        handler.Answer = request => request.RequestUri!.AbsoluteUri switch
        {
            var url when url.StartsWith("https://management.azure.com/subscriptions?") =>
                Ok("""{"value":[{"subscriptionId":"66666666-6666-4666-8666-666666666666","displayName":"Contoso Production"}]}"""),
            var url when url.Contains("/components/contoso-prd-cargobooking-appi") => Ok("""{"properties":{"AppId":"app-123"}}"""),
            _ => Ok(Fixtures.Read(Fixtures.TimeChart)),
        };
        var target = new KqlTarget(Routes.AppInsights, App: "contoso-prd-cargobooking-appi", ResourceGroup: "contoso-prd-cargobooking-rg", Subscription: "Contoso Production");

        await Client().RunAsync(target, KqlQuery.Prepare("requests | where timestamp > ago(1h)"), "PT2H", Ct);

        handler.Requests.Last().Url.ShouldBe("https://api.applicationinsights.io/v1/apps/app-123/query");
        handler.Requests[1].Url.ShouldContain("/subscriptions/66666666-6666-4666-8666-666666666666/resourceGroups/contoso-prd-cargobooking-rg/");
    }

    [Theory]
    [InlineData(Routes.LogAnalytics, null)]
    [InlineData(Routes.LogAnalytics, "contoso-prd-we-application-logs")]
    [InlineData(Routes.Adx, null)]
    [InlineData("splunk", null)]
    public void RefuseATargetThatDoesNotNameItsStore(string route, string? workspace) =>
        Should.Throw<KqlRefusedException>(() => new KqlTarget(route, workspace).Validated());

    private static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FakeHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Answer { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        public List<(string Url, string Body, string Authorization)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri!.AbsoluteUri, body, request.Headers.Authorization?.ToString() ?? ""));
            return Answer(request);
        }
    }
}
