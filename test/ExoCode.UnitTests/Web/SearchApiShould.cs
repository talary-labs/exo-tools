using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class SearchApiShould : IAsyncLifetime
{
    private const int Port = 5173;

    private readonly ServerSession session = new(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port };
    private CommentFixture fixture = null!;
    private WebApplication app = null!;
    private HttpClient client = null!;

    private string Base => $"/api/reviews/{fixture.Review.Id}";

    public async ValueTask InitializeAsync()
    {
        fixture = await CommentFixture.CreateAsync();
        app = ReviewWebApp.Build(fixture.Services, session, builder => builder.WebHost.UseTestServer(), fixture.Temp.Combine("wwwroot"));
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
    public async Task FindTheFilesThatHoldTheText_InAnyCase_WithTheLinesThatHoldIt()
    {
        var found = await SearchAsync("LINE 1");

        found.Files.ShouldBe([new SearchMatch("src/a.cs", 10), new SearchMatch("src/b.cs", 2)]);
        found.Truncated.ShouldBeFalse();
    }

    [Fact]
    public async Task FindTextOnlyInTheBranchTip_ForACommittedReview()
    {
        fixture.Repo.Write("src/b.cs", "not committed\n");
        await client.PutAsJsonAsync($"{Base}/mode", new { mode = "committed" }, Ct);

        (await SearchAsync("changed 1")).Files.ShouldBe([new SearchMatch("src/a.cs", 1)]);
        (await SearchAsync("not committed")).Files.ShouldBeEmpty();
    }

    [Fact]
    public async Task FindUncommittedText_InTheWorkingTree()
    {
        fixture.Repo.Write("src/b.cs", "not committed\n");
        await fixture.Registry.RefreshNowAsync(fixture.Review, Ct);

        (await SearchAsync("NOT committed")).Files.ShouldBe([new SearchMatch("src/b.cs", 1)]);
    }

    [Fact]
    public async Task FindNothing_WhenNoFileHoldsTheText()
    {
        (await SearchAsync("-e nowhere")).Files.ShouldBeEmpty();
    }

    [Fact]
    public async Task RejectAnEmptySearch()
    {
        var response = await client.GetAsync($"{Base}/search?text=%20", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<SearchResponse> SearchAsync(string text) =>
        (await client.GetFromJsonAsync<SearchResponse>($"{Base}/search?text={Uri.EscapeDataString(text)}", Ct))!;
}
