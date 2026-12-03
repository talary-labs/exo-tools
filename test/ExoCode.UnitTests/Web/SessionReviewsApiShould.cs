using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class SessionReviewsApiShould : IAsyncLifetime
{
    private const int Port = 5173;

    private readonly ServerSession session = new ServerSession(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port, KeepAliveInterval = TimeSpan.FromSeconds(30) };
    private CommentFixture fixture = null!;
    private WebApplication app = null!;
    private HttpClient client = null!;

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
    public async Task ListTheReview_WithItsRepoBranchAndLevel()
    {
        var review = (await ListAsync()).ShouldHaveSingleItem();

        review.GetProperty("id").GetString().ShouldBe(fixture.Review.Id);
        review.GetProperty("repoName").GetString().ShouldBe("repo");
        review.GetProperty("branch").GetString().ShouldBe("feature");
        review.GetProperty("base").GetString().ShouldBe("main");
        review.GetProperty("worktree").ValueKind.ShouldBe(JsonValueKind.Null);
        review.GetProperty("level").GetString().ShouldBe("in-progress");
    }

    [Fact]
    public async Task NameTheWorktree_OfABranchCheckedOutInALinkedWorktree()
    {
        var folder = fixture.Temp.Combine("repo-other");
        fixture.Repo.Git("worktree", "add", "--quiet", "-b", "other", folder, "main");
        await fixture.Registry.OpenAsync(folder, null, null, Ct);

        var reviews = await ListAsync();

        reviews.Select(r => r.GetProperty("branch").GetString()).ShouldBe(["feature", "other"]);
        reviews[1].GetProperty("repoName").GetString().ShouldBe("repo");
        reviews[1].GetProperty("worktree").GetString().ShouldBe("repo-other");
    }

    [Fact]
    public async Task SayItNeedsYou_WhenTheAgentRepliedLast()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(fixture.Review, Ct);
        await fixture.Comments.AgentReplyAsync(fixture.Review, thread.Id, "Done, see line 2.", null, Ct);

        (await ListAsync()).ShouldHaveSingleItem().GetProperty("level").GetString().ShouldBe("needs-you");
    }

    [Fact]
    public async Task SayDone_OnceTheReviewIsFinished()
    {
        await fixture.Comments.FinishAsync(fixture.Review, FinishChoices.None, Ct);

        (await ListAsync()).ShouldHaveSingleItem().GetProperty("level").GetString().ShouldBe("done");
    }

    private async Task<JsonElement[]> ListAsync() =>
        [.. JsonDocument.Parse(await client.GetStringAsync("/api/reviews", Ct)).RootElement.EnumerateArray()];
}
