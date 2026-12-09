using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using NSubstitute;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class LiveModeApiShould : IAsyncLifetime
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
    public async Task ReportTheModeVersionAndUncommittedFiles()
    {
        fixture.Repo.Write("src/a.cs", CommentFixture.Lines(60, number => number == 1 ? "changed 1" : $"line {number}") + "added\n");
        await fixture.Registry.RefreshNowAsync(fixture.Review, Ct);

        var review = await GetReviewAsync();

        review.GetProperty("mode").GetString().ShouldBe("workingTree");
        review.GetProperty("modeReason").ValueKind.ShouldBe(JsonValueKind.Null);
        review.GetProperty("workingTreeVersion").GetString().ShouldBe(fixture.Review.Snapshot.WorkingTreeVersion);
        review.GetProperty("uncommittedCount").GetInt32().ShouldBe(0);
        review.GetProperty("head").GetString().ShouldBe(fixture.Repo.Head());
        var file = review.GetProperty("files").EnumerateArray().Single(entry => entry.GetProperty("path").GetString() == "src/a.cs");
        file.GetProperty("uncommitted").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task OpenTheFolderOfTheReview_AndNoOtherFolder()
    {
        var folders = fixture.Services.GetRequiredService<IFolderOpener>();
        folders.Open(default!).ReturnsForAnyArgs((string?)null);
        folders.ClearReceivedCalls();

        var response = await client.PostAsJsonAsync($"{Base}/folder/open", new { folder = "C:/Windows" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        folders.Received(1).Open(fixture.Review.Snapshot.RepoRoot);
        folders.ReceivedWithAnyArgs(1).Open(default!);
    }

    [Fact]
    public async Task SayWhyTheFolderDidNotOpen()
    {
        fixture.Services.GetRequiredService<IFolderOpener>().Open(default!).ReturnsForAnyArgs("The folder is not there.");

        var response = await client.PostAsync($"{Base}/folder/open", null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("message").GetString().ShouldBe("The folder is not there.");
    }

    [Fact]
    public async Task AnswerNotFound_WhenTheReviewOfTheFolderIsNotOpen()
    {
        var response = await client.PostAsync("/api/reviews/nope/folder/open", null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SwitchToCommittedCode_AndReportItWithNoVersion()
    {
        var response = await client.PutAsJsonAsync($"{Base}/mode", new { mode = "committed" }, Ct);
        var review = await GetReviewAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        review.GetProperty("mode").GetString().ShouldBe("committed");
        review.GetProperty("workingTreeVersion").ValueKind.ShouldBe(JsonValueKind.Null);
        review.GetProperty("files")[0].GetProperty("uncommitted").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task RefuseTheWorkingTreeWith409_WhenTheBranchIsNotCheckedOut()
    {
        await client.PutAsJsonAsync($"{Base}/mode", new { mode = "committed" }, Ct);
        fixture.Repo.Git("checkout", "--quiet", "main");

        var response = await client.PutAsJsonAsync($"{Base}/mode", new { mode = "workingTree" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorCodeAsync(response)).ShouldBe("branch-not-checked-out");
    }

    [Fact]
    public async Task RefuseAnUnknownMode()
    {
        var response = await client.PutAsJsonAsync($"{Base}/mode", new { mode = "staged" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("invalid-mode");
    }

    [Fact]
    public async Task AnswerNone_WhenNothingIsSentWithinTheWait()
    {
        var pending = await PendingAsync(waitSec: 1);

        pending.GetProperty("status").GetString().ShouldBe("none");
        pending.TryGetProperty("batchId", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task AnswerFeedbackAtOnce_WhenABatchIsAlreadyWaiting()
    {
        await fixture.ThreadAsync(40, 40);
        await fixture.ThreadAsync(41, 41);
        await fixture.Comments.SendAsync(fixture.Review, Ct);

        var stopwatch = Stopwatch.StartNew();
        var pending = await PendingAsync(waitSec: 60);

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
        pending.GetProperty("status").GetString().ShouldBe("feedback");
        pending.GetProperty("batchId").GetString().ShouldBe("b_0001");
        pending.GetProperty("commentCount").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AnswerFeedback_WhenTheDeveloperSendsDuringTheWait()
    {
        await fixture.ThreadAsync(40, 40);
        var waiting = PendingAsync(waitSec: 60);
        await Task.Delay(200, Ct);

        await fixture.Comments.SendAsync(fixture.Review, Ct);
        var pending = await waiting.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        pending.GetProperty("status").GetString().ShouldBe("feedback");
        pending.GetProperty("commentCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AnswerFinished_WhenTheDeveloperFinishes()
    {
        var waiting = PendingAsync(waitSec: 60);
        await Task.Delay(200, Ct);

        await fixture.Comments.FinishAsync(fixture.Review, FinishChoices.None, Ct);
        var pending = await waiting.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        pending.GetProperty("status").GetString().ShouldBe("finished");
    }

    [Fact]
    public async Task NeverMarkTheBatchDelivered_SoWaitForFeedbackStillReturnsIt()
    {
        await fixture.ThreadAsync(40, 40);
        await fixture.Comments.SendAsync(fixture.Review, Ct);

        await PendingAsync(waitSec: 1);
        var again = await PendingAsync(waitSec: 1);
        var delivered = await fixture.Services.GetRequiredService<FeedbackWaiter>().WaitAsync(fixture.Review, TimeSpan.FromSeconds(1), null, Ct);
        var afterDelivery = await PendingAsync(waitSec: 1);

        again.GetProperty("status").GetString().ShouldBe("feedback");
        delivered.Status.ShouldBe("feedback");
        delivered.BatchId.ShouldBe("b_0001");
        afterDelivery.GetProperty("status").GetString().ShouldBe("none");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public async Task RefuseAWaitOutsideOneTo120Seconds(int waitSec)
    {
        var response = await client.GetAsync($"{Base}/feedback/pending?waitSec={waitSec}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Answer409_WhenTheReviewIsClosed()
    {
        await fixture.Registry.CloseAsync(fixture.Review, Ct);

        var response = await client.GetAsync($"{Base}/feedback/pending?waitSec=1", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    private async Task<JsonElement> GetReviewAsync() =>
        JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

    private async Task<JsonElement> PendingAsync(int waitSec)
    {
        var response = await client.GetAsync($"{Base}/feedback/pending?waitSec={waitSec}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("error").GetString();
}
