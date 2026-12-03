using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class ReviewWebAppShould : IAsyncLifetime
{
    private const int Port = 5173;
    private const string IndexHtml = "<!doctype html><title>ExoCode</title>";

    private readonly TempFolder temp = new();
    private readonly ServiceProvider services = Services(Port);
    private readonly ServerSession session = new ServerSession(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port, KeepAliveInterval = TimeSpan.FromMilliseconds(200) };
    private TestRepo repo = null!;
    private WebApplication app = null!;
    private string reviewId = null!;

    public async ValueTask InitializeAsync()
    {
        repo = RepoWithFeatureBranch(temp);
        repo.Git("mv", "src/b.cs", "src/renamed.cs");
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        reviewId = (await services.GetRequiredService<ReviewRegistry>().OpenAsync(repo.Root, null, null, Ct)).Id;

        var webRoot = temp.Combine("wwwroot");
        Directory.CreateDirectory(webRoot);
        await File.WriteAllTextAsync(Path.Combine(webRoot, "index.html"), IndexHtml, Ct);
        await File.WriteAllTextAsync(Path.Combine(webRoot, "app.js"), "console.log(1);", Ct);
        Directory.CreateDirectory(Path.Combine(webRoot, "assets"));
        await File.WriteAllTextAsync(Path.Combine(webRoot, "assets", "index.js"), "console.log(2);", Ct);

        app = ReviewWebApp.Build(services, session, builder => builder.WebHost.UseTestServer(), webRoot);
        await app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await app.DisposeAsync();
        await services.DisposeAsync();
        temp.Dispose();
    }

    [Theory]
    [InlineData("http://evil.example:5173/")]
    [InlineData("http://127.0.0.1:9999/")]
    [InlineData("http://192.168.1.10:5173/")]
    public async Task Forbid_WhenTheHostIsNotTheLocalAddress(string address)
    {
        using var client = Client(address, token: session.Token);

        var response = await client.GetAsync($"/api/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("http://127.0.0.1:5173/")]
    [InlineData("http://localhost:5173/")]
    public async Task Allow_WhenTheHostIsTheLocalAddress(string address)
    {
        using var client = Client(address, token: session.Token);

        var response = await client.GetAsync($"/api/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AnswerTheToolsVersion_ForThePagesUpdateNotice()
    {
        // An empty folder as the package source keeps the check off the network.
        Environment.SetEnvironmentVariable(Exo.Platform.Hosting.ToolUpdates.SourceVariable, temp.Combine("packages"));
        using var client = Client(token: session.Token);

        var version = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/api/version", Ct)).RootElement;

        version.GetProperty("current").GetString().ShouldNotBeNullOrEmpty();
        version.GetProperty("updateAvailable").ValueKind.ShouldBeOneOf(System.Text.Json.JsonValueKind.True, System.Text.Json.JsonValueKind.False);
    }

    [Fact]
    public async Task RejectWithoutData_WhenTheTokenIsMissing()
    {
        using var client = Client();

        var response = await client.GetAsync($"/api/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ServeThePageShellWithoutTheToken_SoAPointerLinkOpens()
    {
        using var client = Client();

        var page = await client.GetAsync($"/reviews/{reviewId}?file=src/a.cs&lines=1-2&side=head&note=n_1", Ct);
        var script = await client.GetAsync("/assets/index.js", Ct);

        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await page.Content.ReadAsStringAsync(Ct)).ShouldBe(IndexHtml);
        script.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await script.Content.ReadAsStringAsync(Ct)).ShouldBe("console.log(2);");
    }

    [Theory]
    [InlineData("/api/reviews/{0}")]
    [InlineData("/api/reviews/{0}/explanations")]
    [InlineData("/api/reviews/{0}/threads")]
    [InlineData("/api/reviews/{0}/tree")]
    [InlineData("/api/events?review={0}")]
    [InlineData("/")]
    [InlineData("/app.js")]
    public async Task StillRejectWithoutData_WhenTheTokenIsMissingOutsideThePageShell(string path)
    {
        using var client = Client(token: "wrong-token");

        var response = await client.GetAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, path, reviewId), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task RejectWritesToThePageShellPath_WithoutTheToken()
    {
        using var client = Client();

        var response = await client.PostAsync($"/reviews/{reviewId}", null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ForbidThePageShell_WhenTheHostIsNotTheLocalAddress()
    {
        using var client = Client("http://evil.example:5173/");

        var response = await client.GetAsync($"/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Reject_WhenTheTokenIsWrong()
    {
        using var client = Client(token: "wrong-token");

        var response = await client.GetAsync("/", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Allow_WhenTheTokenCookieIsSent()
    {
        using var client = Client();
        client.DefaultRequestHeaders.Add("Cookie", $"{session.CookieName}={session.Token}");

        var response = await client.GetAsync($"/api/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Allow_WhenAnotherServersCookieIsSentToo()
    {
        using var client = Client();
        client.DefaultRequestHeaders.Add("Cookie", $"exocode_token_5174=other-token; {session.CookieName}={session.Token}");

        var response = await client.GetAsync($"/api/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public void NameTheCookieAfterThePort() =>
        new ServerSession(ReviewSession.ToolName, "a", ReviewSession.ShellPaths) { Port = 5174 }.CookieName.ShouldNotBe(session.CookieName);

    [Fact]
    public async Task MoveTheTokenIntoAScriptProofCookieAndRedirectWithoutIt()
    {
        using var client = Client();

        var response = await client.GetAsync($"/reviews/{reviewId}?token={session.Token}&file=src%2Fa.cs", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/reviews/{reviewId}?file=src%2Fa.cs");
        var cookie = response.Headers.GetValues("Set-Cookie").ShouldHaveSingleItem().ToLowerInvariant();
        cookie.ShouldStartWith($"{session.CookieName}={session.Token}".ToLowerInvariant());
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("samesite=strict");
        cookie.ShouldContain("path=/");
    }

    [Fact]
    public async Task ReturnTheReviewInTheDocumentedShape()
    {
        using var client = Client(token: session.Token);

        var json = await client.GetStringAsync($"/api/reviews/{reviewId}", Ct);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var snapshot = services.GetRequiredService<ReviewRegistry>().Find(reviewId)!.Snapshot;
        root.GetProperty("id").GetString().ShouldBe(reviewId);
        root.GetProperty("repoName").GetString().ShouldBe("repo");
        root.GetProperty("repoRoot").GetString().ShouldBe(snapshot.RepoRoot);
        root.GetProperty("branch").GetString().ShouldBe("feature");
        root.GetProperty("base").GetString().ShouldBe("main");
        root.GetProperty("baseRef").GetString().ShouldBe("main");
        root.GetProperty("mergeBase").GetString().ShouldBe(snapshot.MergeBase);
        root.GetProperty("head").GetString().ShouldBe(snapshot.Head);
        root.GetProperty("baseStale").GetBoolean().ShouldBeFalse();
        root.GetProperty("uncommittedCount").GetInt32().ShouldBe(0);

        var files = root.GetProperty("files").EnumerateArray().ToList();
        files.Select(file => file.GetProperty("path").GetString()).ShouldBe(["src/a.cs", "src/renamed.cs"]);
        var modified = files[0];
        modified.GetProperty("oldPath").ValueKind.ShouldBe(JsonValueKind.Null);
        modified.GetProperty("status").GetString().ShouldBe("modified");
        modified.GetProperty("binary").GetBoolean().ShouldBeFalse();
        modified.GetProperty("large").GetBoolean().ShouldBeFalse();
        modified.GetProperty("baseBlob").GetString().ShouldBe(snapshot.Files[0].BaseBlob);
        modified.GetProperty("headBlob").GetString().ShouldBe(snapshot.Files[0].HeadBlob);
        modified.GetProperty("viewed").GetBoolean().ShouldBeFalse();
        files[1].GetProperty("status").GetString().ShouldBe("renamed");
        files[1].GetProperty("oldPath").GetString().ShouldBe("src/b.cs");
    }

    [Fact]
    public async Task ReturnNotFound_ForAnUnknownReview()
    {
        using var client = Client(token: session.Token);

        (await client.GetAsync("/api/reviews/000000000000", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/reviews/000000000000/tree", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/reviews/000000000000/content?path=a.cs&side=head", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/events?review=000000000000", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync("/api/reviews/000000000000/viewed", new { path = "src/a.cs", viewed = true }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ListEveryFileInTheBranchTip()
    {
        using var client = Client(token: session.Token);

        var json = await client.GetStringAsync($"/api/reviews/{reviewId}/tree", Ct);

        json.ShouldBe("""{"paths":["README.md","src/a.cs","src/renamed.cs"]}""");
    }

    [Fact]
    public async Task ReturnFileContentForEachSide()
    {
        using var client = Client(token: session.Token);

        var head = await client.GetStringAsync($"/api/reviews/{reviewId}/content?path=src/a.cs&side=head", Ct);
        var renamedBase = await client.GetStringAsync($"/api/reviews/{reviewId}/content?path=src/renamed.cs&side=base&force=false", Ct);

        head.ShouldBe("""{"path":"src/a.cs","side":"head","binary":false,"large":false,"size":19,"content":"class A { int x; }\n"}""");
        renamedBase.ShouldContain("\"content\":\"class B {}\\n\"");
    }

    [Fact]
    public async Task ReturnUnchangedFileContent()
    {
        using var client = Client(token: session.Token);

        var readme = await client.GetStringAsync($"/api/reviews/{reviewId}/content?path=README.md&side=head", Ct);

        readme.ShouldContain("\"content\":\"# Readme\\n\"");
    }

    [Fact]
    public async Task ReturnNotFound_ForAPathOutsideTheReview()
    {
        using var client = Client(token: session.Token);

        var content = await client.GetAsync($"/api/reviews/{reviewId}/content?path=missing.cs&side=head", Ct);
        var viewed = await client.PutAsJsonAsync($"/api/reviews/{reviewId}/viewed", new { path = "README.md", viewed = true }, Ct);

        content.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        viewed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReturnBadRequest_ForAnUnknownSide()
    {
        using var client = Client(token: session.Token);

        var response = await client.GetAsync($"/api/reviews/{reviewId}/content?path=src/a.cs&side=left", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TickAFileAsViewed()
    {
        using var client = Client(token: session.Token);

        var response = await client.PutAsJsonAsync($"/api/reviews/{reviewId}/viewed", new { path = "src/a.cs", viewed = true }, Ct);
        var json = await client.GetStringAsync($"/api/reviews/{reviewId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        json.ShouldContain("\"path\":\"src/a.cs\"");
        JsonDocument.Parse(json).RootElement.GetProperty("files")[0].GetProperty("viewed").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task SendReviewUpdated_WhenANewCommitLands()
    {
        using var client = Client(token: session.Token);
        using var response = await client.GetAsync($"/api/events?review={reviewId}", HttpCompletionOption.ResponseHeadersRead, Ct);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");
        using var stream = new StreamReader(await response.Content.ReadAsStreamAsync(Ct), Encoding.UTF8);
        (await stream.ReadLineAsync(Ct)).ShouldBe(": connected");

        var newHead = repo.Write("src/a.cs", "class A { int z; }\n").Commit();
        await services.GetRequiredService<ReviewRegistry>().RefreshAsync(Ct);

        var lines = await ReadUntilAsync(stream, line => line.StartsWith("data:", StringComparison.Ordinal));
        lines[^2].ShouldBe("event: review-updated");
        lines[^1].ShouldBe($$"""data: {"reviewId":"{{reviewId}}","head":"{{newHead}}"}""");
    }

    [Fact]
    public async Task SendKeepAliveComments_WhileNothingHappens()
    {
        using var client = Client(token: session.Token);
        using var response = await client.GetAsync($"/api/events?review={reviewId}", HttpCompletionOption.ResponseHeadersRead, Ct);
        using var stream = new StreamReader(await response.Content.ReadAsStreamAsync(Ct), Encoding.UTF8);

        var lines = await ReadUntilAsync(stream, line => line == ": keep-alive");

        lines.ShouldContain(": keep-alive");
    }

    [Fact]
    public async Task ServeTheIndexPage_ForPageRoutes()
    {
        using var client = Client(token: session.Token);

        var page = await client.GetStringAsync($"/reviews/{reviewId}", Ct);
        var root = await client.GetStringAsync("/", Ct);

        page.ShouldBe(IndexHtml);
        root.ShouldBe(IndexHtml);
    }

    [Fact]
    public async Task ServeStaticFiles()
    {
        using var client = Client(token: session.Token);

        var script = await client.GetStringAsync("/app.js", Ct);

        script.ShouldBe("console.log(1);");
    }

    [Fact]
    public async Task ReturnNotFound_ForUnknownApiPathsAndMissingFiles()
    {
        using var client = Client(token: session.Token);

        (await client.GetAsync("/api/unknown", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/missing.js", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private HttpClient Client(string address = "http://127.0.0.1:5173/", string? token = null)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri(address);
        if (token is not null)
        {
            client.DefaultRequestHeaders.Add(ServerSession.HeaderName, token);
        }

        return client;
    }

    private static async Task<List<string>> ReadUntilAsync(StreamReader stream, Func<string, bool> stop)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        List<string> lines = [];
        while (await stream.ReadLineAsync(timeout.Token) is { } line)
        {
            lines.Add(line);
            if (stop(line))
            {
                break;
            }
        }

        return lines;
    }
}
