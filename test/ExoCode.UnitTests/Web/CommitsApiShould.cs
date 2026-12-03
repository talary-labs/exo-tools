using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class CommitsApiShould : IAsyncLifetime
{
    private const int Port = 5173;

    private readonly ServerSession session = new ServerSession(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port, KeepAliveInterval = TimeSpan.FromSeconds(30) };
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
    public async Task ListTheBranchsCommits_WithTheCommitTheDeveloperSawBefore()
    {
        var older = fixture.Repo.Head();
        var newer = fixture.Repo.Write("src/b.cs", "changed\n").Commit("Change b");
        await fixture.Registry.RefreshNowAsync(fixture.Review, Ct);
        (await client.PutAsJsonAsync($"{Base}/commits/seen", new { commit = older }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var commits = await GetJsonAsync($"{Base}/commits");

        commits.GetProperty("commits").EnumerateArray().Select(c => c.GetProperty("sha").GetString()).ShouldBe([newer, older]);
        commits.GetProperty("seen").GetString().ShouldBe(older);
        commits.GetProperty("uncommittedFiles").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task GiveOneCommitsFiles_AndTheContentOfThatVersion()
    {
        var first = fixture.Repo.Head();
        fixture.Repo.Write("src/a.cs", "rewritten\n").Commit("Rewrite a");
        await fixture.Registry.RefreshNowAsync(fixture.Review, Ct);

        var files = await GetJsonAsync($"{Base}/commits/{first}/files");
        var file = files.EnumerateArray().ShouldHaveSingleItem();
        var blob = file.GetProperty("headBlob").GetString()!;
        var content = await GetJsonAsync($"{Base}/content?path=src/a.cs&side=head&blob={blob}");

        file.GetProperty("path").GetString().ShouldBe("src/a.cs");
        content.GetProperty("content").GetString()!.ShouldStartWith("changed 1\n");
    }

    [Fact]
    public async Task RefuseACommitThatIsNotOnTheBranch()
    {
        var mainCommit = fixture.Repo.Head("main");

        var response = await client.GetAsync($"{Base}/commits/{mainCommit}/files", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GiveTheUncommittedFiles_AgainstTheBranchTip()
    {
        fixture.Repo.Write("src/b.cs", "not committed\n");
        await fixture.Registry.RefreshNowAsync(fixture.Review, Ct);

        var commits = await GetJsonAsync($"{Base}/commits");
        var files = await GetJsonAsync($"{Base}/commits/uncommitted/files");

        commits.GetProperty("uncommittedFiles").GetInt32().ShouldBe(1);
        var file = files.EnumerateArray().ShouldHaveSingleItem();
        file.GetProperty("path").GetString().ShouldBe("src/b.cs");
        file.GetProperty("status").GetString().ShouldBe("modified");
        file.GetProperty("baseBlob").GetString().ShouldBe(fixture.Repo.Git("rev-parse", "HEAD:src/b.cs"));
    }

    [Fact]
    public async Task AnswerNotFound_ForABlobTheRepoDoesNotHave()
    {
        var response = await client.GetAsync($"{Base}/content?path=src/a.cs&side=head&blob={new string('a', 40)}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<JsonElement> GetJsonAsync(string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
