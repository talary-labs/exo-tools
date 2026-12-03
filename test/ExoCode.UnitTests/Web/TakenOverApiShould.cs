using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class TakenOverApiShould : IAsyncLifetime
{
    private const int Port = 5173;

    private readonly ServerSession session = new ServerSession(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port, KeepAliveInterval = TimeSpan.FromSeconds(30) };
    private readonly OtherProcess other = new();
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

        var location = await fixture.Services.GetRequiredService<GitReader>().LocateAsync(fixture.Repo.Root, Ct);
        other.Holds(SessionFile.PathFor(location.GitDir, "feature"), fixture.Review.Id);
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.DisposeAsync();
        fixture.Dispose();
        other.Dispose();
    }

    [Fact]
    public async Task RefuseANewThread_WithTheTakenOverCode()
    {
        var response = await client.PostAsJsonAsync(
            $"{Base}/threads", new { file = "src/a.cs", side = "head", startLine = 40, endLine = 40, body = "x" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("error").GetString()
            .ShouldBe("review-taken-over");
    }

    [Fact]
    public async Task RefuseAViewedTick_WithTheTakenOverCode()
    {
        var response = await client.PutAsJsonAsync($"{Base}/viewed", new { path = "src/a.cs", viewed = true }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task SayTheReviewWasTakenOver_AfterTheNextRefresh()
    {
        await fixture.Registry.RefreshAsync(Ct);

        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        review.GetProperty("takenOver").GetBoolean().ShouldBeTrue();
        review.GetProperty("closed").GetBoolean().ShouldBeTrue();
    }
}
