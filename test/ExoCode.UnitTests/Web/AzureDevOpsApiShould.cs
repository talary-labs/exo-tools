using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using ExoCode.AzureDevOps;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.FakeAzureDevOpsReader;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class AzureDevOpsApiShould : IAsyncLifetime
{
    private const int Port = 5173;

    private readonly ServerSession session = new ServerSession(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port, KeepAliveInterval = TimeSpan.FromSeconds(30) };
    private AzureDevOpsFixture fixture = null!;
    private WebApplication app = null!;
    private HttpClient client = null!;

    private string Base => $"/api/reviews/{fixture.Review.Id}";

    private string Head => fixture.Review.Snapshot.Head;

    public async ValueTask InitializeAsync()
    {
        fixture = await AzureDevOpsFixture.CreateAsync();
        var comments = fixture.Comments;
        app = ReviewWebApp.Build(comments.Services, session, builder => builder.WebHost.UseTestServer(), comments.Temp.Combine("wwwroot"));
        await app.StartAsync(Ct);
        client = app.GetTestClient();
        client.BaseAddress = new Uri($"http://127.0.0.1:{Port}/");
        client.DefaultRequestHeaders.Add(ServerSession.HeaderName, session.Token);
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.DisposeAsync();
        fixture.Dispose();
    }

    [Fact]
    public async Task ReturnThePullRequestAndTheFetchState_WithTheReview()
    {
        // Arrange
        fixture.Reader.Iteration = new AzureDevOpsIteration(3, Head, fixture.Review.Snapshot.MergeBase);
        await fixture.FetchAsync(Thread(1015017, "src/a.cs", 40, Head));

        // Act
        var review = await GetJsonAsync(Base);

        // Assert
        var pullRequest = review.GetProperty("pullRequest");
        pullRequest.GetProperty("id").GetInt32().ShouldBe(111709);
        pullRequest.GetProperty("title").GetString().ShouldBe(PullRequest.Title);
        pullRequest.GetProperty("url").GetString().ShouldBe(
            "https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection/pullrequest/111709");
        pullRequest.GetProperty("isDraft").GetBoolean().ShouldBeFalse();
        pullRequest.GetProperty("iteration").GetInt32().ShouldBe(3);
        pullRequest.GetProperty("sourceCommit").GetString().ShouldBe(Head);
        pullRequest.GetProperty("matchesHead").GetBoolean().ShouldBeTrue();
        var azureDevOps = review.GetProperty("azureDevOps");
        azureDevOps.GetProperty("state").GetString().ShouldBe("ok");
        azureDevOps.GetProperty("message").ValueKind.ShouldBe(JsonValueKind.Null);
        azureDevOps.GetProperty("fetchedAt").ValueKind.ShouldBe(JsonValueKind.String);
        azureDevOps.GetProperty("loading").GetBoolean().ShouldBeFalse();
        var file = review.GetProperty("files").EnumerateArray().Single(entry => entry.GetProperty("path").GetString() == "src/a.cs");
        file.GetProperty("openThreads").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task ReturnTheNoticeState_AndKeepTheEarlierPullRequest_WhenNoLongerLoggedIn()
    {
        // Arrange
        fixture.Reader.LookupState = AzureDevOpsState.NotLoggedIn;
        await fixture.FetchAsync();

        // Act
        var review = await GetJsonAsync(Base);

        // Assert
        review.GetProperty("pullRequest").GetProperty("id").GetInt32().ShouldBe(111709);
        review.GetProperty("azureDevOps").GetProperty("state").GetString().ShouldBe("not-logged-in");
        review.GetProperty("azureDevOps").GetProperty("message").GetString().ShouldBe("Run az login to read from Azure DevOps.");
    }

    [Fact]
    public async Task ListAzureDevOpsThreads_NextToExoCodeThreads()
    {
        // Arrange
        await fixture.Comments.ThreadAsync(1, 1);
        await fixture.FetchAsync(Thread(1015017, "src/a.cs", 40, Head), Thread(5, null, null, null));

        // Act
        var threads = (await GetJsonAsync($"{Base}/threads")).GetProperty("threads").EnumerateArray().ToList();

        // Assert
        threads.Count.ShouldBe(3);
        var exocode = threads[0];
        exocode.GetProperty("source").GetString().ShouldBe("exocode");
        exocode.GetProperty("adoStatus").ValueKind.ShouldBe(JsonValueKind.Null);
        exocode.GetProperty("adoThreadId").ValueKind.ShouldBe(JsonValueKind.Null);
        exocode.GetProperty("overview").GetBoolean().ShouldBeFalse();
        exocode.GetProperty("comments")[0].GetProperty("author").TryGetProperty("isBot", out _).ShouldBeFalse();

        var inline = threads[1];
        inline.GetProperty("id").GetString().ShouldBe("ado_1015017");
        inline.GetProperty("source").GetString().ShouldBe("azure-devops");
        inline.GetProperty("adoThreadId").GetInt32().ShouldBe(1015017);
        inline.GetProperty("adoStatus").GetString().ShouldBe("active");
        inline.GetProperty("url").GetString().ShouldBe($"{PullRequest.Url}?discussionId=1015017");
        inline.GetProperty("file").GetString().ShouldBe("src/a.cs");
        inline.GetProperty("side").GetString().ShouldBe("head");
        inline.GetProperty("startLine").GetInt32().ShouldBe(40);
        inline.GetProperty("endLine").GetInt32().ShouldBe(40);
        inline.GetProperty("anchor").GetProperty("code").GetString().ShouldBe("line 40");
        inline.GetProperty("outdated").GetBoolean().ShouldBeFalse();
        inline.GetProperty("overview").GetBoolean().ShouldBeFalse();
        inline.GetProperty("resolved").GetBoolean().ShouldBeFalse();
        var comment = inline.GetProperty("comments")[0];
        comment.GetProperty("id").GetString().ShouldBe("ado_1015017_1");
        comment.GetProperty("author").GetProperty("kind").GetString().ShouldBe("azure-devops");
        comment.GetProperty("author").GetProperty("name").GetString().ShouldBe("Alex Reviewer");
        comment.GetProperty("author").GetProperty("isBot").GetBoolean().ShouldBeFalse();
        comment.GetProperty("state").GetString().ShouldBe("published");
        comment.GetProperty("createdAt").GetString().ShouldBe("2026-10-12T14:15:14Z");

        var overview = threads[2];
        overview.GetProperty("file").ValueKind.ShouldBe(JsonValueKind.Null);
        overview.GetProperty("side").ValueKind.ShouldBe(JsonValueKind.Null);
        overview.GetProperty("anchor").ValueKind.ShouldBe(JsonValueKind.Null);
        overview.GetProperty("overview").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task StartAFetch_FromTheRefreshRoute()
    {
        // Arrange
        await fixture.FetchAsync();
        var lookups = fixture.Reader.Lookups;

        // Act
        var response = await client.PostAsync($"{Base}/azure-devops/refresh", null, Ct);
        await fixture.Sync.Start(fixture.Review).Completed.WaitAsync(Ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"loading":true}""");
        fixture.Reader.Lookups.ShouldBeGreaterThan(lookups);
        (await client.PostAsync("/api/reviews/000000000000/azure-devops/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AcceptRepliesAndResolve_OnAzureDevOpsThreads_ButNotEditsOfTheirComments()
    {
        // Arrange
        await fixture.FetchAsync(Thread(1015017, "src/a.cs", 40, Head));

        // Act
        var reply = await client.PostAsJsonAsync($"{Base}/threads/ado_1015017/comments", new { body = "Agent, please do this" }, Ct);
        var resolve = await client.PutAsJsonAsync($"{Base}/threads/ado_1015017/resolved", new { resolved = true }, Ct);
        var edit = await client.PatchAsJsonAsync($"{Base}/comments/ado_1015017_1", new { body = "x" }, Ct);
        var delete = await client.DeleteAsync($"{Base}/comments/ado_1015017_1", Ct);

        // Assert
        reply.StatusCode.ShouldBe(HttpStatusCode.Created);
        resolve.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        edit.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await edit.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"error":"not-a-draft"}""");
        delete.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var thread = (await GetJsonAsync($"{Base}/threads")).GetProperty("threads")[0];
        thread.GetProperty("resolved").GetBoolean().ShouldBeTrue();
        thread.GetProperty("adoStatus").GetString().ShouldBe("active");
        thread.GetProperty("comments")[1].GetProperty("state").GetString().ShouldBe("draft");
    }

    [Fact]
    public async Task SendAzureDevOpsEventsOnTheStream()
    {
        // Arrange
        await fixture.FetchAsync();
        fixture.Reader.Threads = [Thread(1015017, "src/a.cs", 40, Head)];
        using var response = await client.GetAsync($"/api/events?review={fixture.Review.Id}", HttpCompletionOption.ResponseHeadersRead, Ct);
        using var stream = new StreamReader(await response.Content.ReadAsStreamAsync(Ct), Encoding.UTF8);
        (await stream.ReadLineAsync(Ct)).ShouldBe(": connected");
        var id = fixture.Review.Id;

        // Act
        await client.PostAsync($"{Base}/azure-devops/refresh", null, Ct);

        // Assert
        var events = await ReadEventsAsync(stream, 3);
        events.ShouldBe([
            ("azure-devops-updated", $$"""{"reviewId":"{{id}}","state":"ok","loading":true}"""),
            ("azure-devops-updated", $$"""{"reviewId":"{{id}}","state":"ok","loading":false}"""),
            ("threads-updated", $$"""{"reviewId":"{{id}}","reason":"azure-devops"}"""),
        ]);
    }

    private async Task<JsonElement> GetJsonAsync(string path) =>
        JsonDocument.Parse(await client.GetStringAsync(path, Ct)).RootElement;

    private static async Task<List<(string Name, string Data)>> ReadEventsAsync(StreamReader stream, int count)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        List<(string, string)> events = [];
        string? name = null;
        while (events.Count < count && await stream.ReadLineAsync(timeout.Token) is { } line)
        {
            if (line.StartsWith("event: ", StringComparison.Ordinal))
            {
                name = line["event: ".Length..];
            }
            else if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                events.Add((name!, line["data: ".Length..]));
            }
        }

        return events;
    }
}
