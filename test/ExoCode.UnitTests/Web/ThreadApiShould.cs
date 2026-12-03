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

public sealed class ThreadApiShould : IAsyncLifetime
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
    public async Task StartAThread_AndListIt()
    {
        var created = await client.PostAsJsonAsync(
            $"{Base}/threads", new { file = "src/a.cs", side = "head", startLine = 40, endLine = 42, body = "Use a guard clause." }, Ct);
        var listed = await client.GetStringAsync($"{Base}/threads", Ct);

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var thread = JsonDocument.Parse(await created.Content.ReadAsStringAsync(Ct)).RootElement;
        thread.GetProperty("id").GetString().ShouldStartWith("t_");
        thread.GetProperty("source").GetString().ShouldBe("exocode");
        thread.GetProperty("side").GetString().ShouldBe("head");
        thread.GetProperty("startLine").GetInt32().ShouldBe(40);
        thread.GetProperty("anchor").GetProperty("code").GetString().ShouldBe("line 40\nline 41\nline 42");
        var comment = thread.GetProperty("comments")[0];
        comment.GetProperty("author").GetProperty("kind").GetString().ShouldBe("developer");
        comment.GetProperty("author").GetProperty("name").GetString().ShouldBe("You");
        comment.GetProperty("state").GetString().ShouldBe("draft");
        var threads = JsonDocument.Parse(listed).RootElement.GetProperty("threads");
        threads.GetArrayLength().ShouldBe(1);
        threads[0].GetProperty("outdated").GetBoolean().ShouldBeFalse();
        threads[0].GetProperty("resolved").GetBoolean().ShouldBeFalse();
    }

    [Theory]
    [InlineData("missing.cs", "head", 1, 1, "x", "invalid-file")]
    [InlineData("src/a.cs", "left", 1, 1, "x", "invalid-side")]
    [InlineData("src/a.cs", "head", 9, 1, "x", "invalid-lines")]
    [InlineData("src/a.cs", "head", 1, 1, "", "invalid-body")]
    public async Task RefuseAnInvalidThreadWithAnErrorCode(string file, string side, int start, int end, string body, string code)
    {
        var response = await client.PostAsJsonAsync($"{Base}/threads", new { file, side, startLine = start, endLine = end, body }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        error.GetProperty("error").GetString().ShouldBe(code);
        error.GetProperty("message").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task AddEditAndDeleteADraftReply()
    {
        var thread = await fixture.ThreadAsync(1, 1);

        var added = await client.PostAsJsonAsync($"{Base}/threads/{thread.Id}/comments", new { body = "More" }, Ct);
        var commentId = JsonDocument.Parse(await added.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("id").GetString();
        var edited = await client.PatchAsJsonAsync($"{Base}/comments/{commentId}", new { body = "Even more" }, Ct);
        var deleted = await client.DeleteAsync($"{Base}/comments/{commentId}", Ct);

        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        edited.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await edited.Content.ReadAsStringAsync(Ct)).ShouldContain("\"body\":\"Even more\"");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ReturnNotFound_ForAnUnknownThreadOrComment()
    {
        (await client.PostAsJsonAsync($"{Base}/threads/t_missing/comments", new { body = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PatchAsJsonAsync($"{Base}/comments/c_missing", new { body = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"{Base}/comments/c_missing", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync($"{Base}/threads/t_missing/resolved", new { resolved = true }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/reviews/000000000000/threads", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RefuseToChangeASentComment()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await client.PostAsync($"{Base}/send", null, Ct);

        var edited = await client.PatchAsJsonAsync($"{Base}/comments/{thread.Comments[0].Id}", new { body = "x" }, Ct);
        var deleted = await client.DeleteAsync($"{Base}/comments/{thread.Comments[0].Id}", Ct);

        edited.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await edited.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"error":"not-a-draft"}""");
        deleted.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ResolveASentThread_AndRefuseOneWithOnlyDrafts()
    {
        var draftOnly = await fixture.ThreadAsync(1, 1);

        var refused = await client.PutAsJsonAsync($"{Base}/threads/{draftOnly.Id}/resolved", new { resolved = true }, Ct);
        await client.PostAsync($"{Base}/send", null, Ct);
        var resolved = await client.PutAsJsonAsync($"{Base}/threads/{draftOnly.Id}/resolved", new { resolved = true }, Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"error":"thread-has-only-drafts"}""");
        resolved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task SendTheDrafts_AndRefuseToSendNothing()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.ThreadAsync(2, 2);

        var sent = await client.PostAsync($"{Base}/send", null, Ct);
        var empty = await client.PostAsync($"{Base}/send", null, Ct);

        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await sent.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"batchId":"b_0001","commentCount":2}""");
        empty.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await empty.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"error":"no-drafts"}""");
    }

    [Fact]
    public async Task Finish_AndShowItOnTheReview()
    {
        await fixture.ThreadAsync(1, 1);

        var finished = await client.PostAsync($"{Base}/finish", null, Ct);
        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        finished.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await finished.Content.ReadAsStringAsync(Ct)).RootElement;
        body.GetProperty("head").GetString().ShouldBe(fixture.Review.Snapshot.Head);
        body.GetProperty("sentComments").GetInt32().ShouldBe(1);
        review.GetProperty("finished").GetProperty("head").GetString().ShouldBe(fixture.Review.Snapshot.Head);
        review.GetProperty("finished").GetProperty("at").GetDateTime().ShouldBe(body.GetProperty("finishedAt").GetDateTime());
        review.GetProperty("draftCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task Reopen_AndShowTheReviewIsNoLongerFinished()
    {
        await client.PostAsync($"{Base}/finish", null, Ct);

        var reopened = await client.PostAsync($"{Base}/reopen", null, Ct);
        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        reopened.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        review.GetProperty("finished").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task NameTheSentBatchTheAgentHasNotTaken_OnTheReview()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(fixture.Review, Ct);

        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        review.GetProperty("waitingBatchId").GetString().ShouldBe("b_0001");
    }

    [Fact]
    public async Task ReturnTheCommentFieldsOnTheReview()
    {
        await fixture.ThreadAsync(1, 1);
        await fixture.ThreadAsync(2, 2);

        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        review.GetProperty("draftCount").GetInt32().ShouldBe(2);
        review.GetProperty("finished").ValueKind.ShouldBe(JsonValueKind.Null);
        review.GetProperty("closed").GetBoolean().ShouldBeFalse();
        review.GetProperty("agentWaiting").GetBoolean().ShouldBeFalse();
        review.GetProperty("pullRequest").ValueKind.ShouldBe(JsonValueKind.Null);
        var file = review.GetProperty("files")[0];
        file.GetProperty("path").GetString().ShouldBe("src/a.cs");
        file.GetProperty("openThreads").GetInt32().ShouldBe(2);
        file.GetProperty("hasDrafts").GetBoolean().ShouldBeTrue();
        file.GetProperty("viewed").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task RefuseEveryWrite_WhenTheReviewIsClosed()
    {
        var thread = await fixture.ThreadAsync(1, 1);
        await fixture.Registry.CloseAsync(fixture.Review, Ct);

        HttpResponseMessage[] responses =
        [
            await client.PostAsJsonAsync($"{Base}/threads", new { file = "src/a.cs", side = "head", startLine = 1, endLine = 1, body = "x" }, Ct),
            await client.PostAsJsonAsync($"{Base}/threads/{thread.Id}/comments", new { body = "x" }, Ct),
            await client.PatchAsJsonAsync($"{Base}/comments/{thread.Comments[0].Id}", new { body = "x" }, Ct),
            await client.DeleteAsync($"{Base}/comments/{thread.Comments[0].Id}", Ct),
            await client.PutAsJsonAsync($"{Base}/threads/{thread.Id}/resolved", new { resolved = true }, Ct),
            await client.PostAsync($"{Base}/send", null, Ct),
            await client.PostAsync($"{Base}/finish", null, Ct),
            await client.PutAsJsonAsync($"{Base}/viewed", new { path = "src/a.cs", viewed = true }, Ct),
        ];

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await response.Content.ReadAsStringAsync(Ct)).ShouldBe("""{"error":"review-closed"}""");
        }

        JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement.GetProperty("closed").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task SendThreadAgentAndClosedEventsOnTheStream()
    {
        using var response = await client.GetAsync($"/api/events?review={fixture.Review.Id}", HttpCompletionOption.ResponseHeadersRead, Ct);
        using var stream = new StreamReader(await response.Content.ReadAsStreamAsync(Ct), Encoding.UTF8);
        (await stream.ReadLineAsync(Ct)).ShouldBe(": connected");
        var id = fixture.Review.Id;

        await fixture.ThreadAsync(1, 1);
        await fixture.Comments.SendAsync(fixture.Review, Ct);
        await fixture.Services.GetRequiredService<FeedbackWaiter>().WaitAsync(fixture.Review, TimeSpan.FromSeconds(5), null, Ct);
        await fixture.Registry.CloseAsync(fixture.Review, Ct);

        var events = await ReadEventsAsync(stream, 5);
        events.ShouldBe([
            ("threads-updated", $$"""{"reviewId":"{{id}}","reason":"drafts"}"""),
            ("threads-updated", $$"""{"reviewId":"{{id}}","reason":"sent"}"""),
            ("agent-status", $$"""{"reviewId":"{{id}}","waiting":true,"lastDeliveredBatchId":null}"""),
            ("agent-status", $$"""{"reviewId":"{{id}}","waiting":false,"lastDeliveredBatchId":"b_0001"}"""),
            ("review-closed", $$"""{"reviewId":"{{id}}","takenOver":false}"""),
        ]);
    }

    [Fact]
    public async Task ListTheExplanationsNewestFirst_WithTheirSteps()
    {
        var first = await ExplainAsync("First", 40, 42);
        var second = await ExplainAsync("Second", 1, 1);

        var listed = JsonDocument.Parse(await client.GetStringAsync($"{Base}/explanations", Ct)).RootElement.GetProperty("explanations");

        listed.EnumerateArray().Select(explanation => explanation.GetProperty("id").GetString()).ShouldBe([second, first]);
        var step = listed[1].GetProperty("steps").EnumerateArray().ShouldHaveSingleItem();
        listed[1].GetProperty("title").GetString().ShouldBe("Retries");
        listed[1].GetProperty("summary").GetString().ShouldBe("How retries work.");
        listed[1].GetProperty("createdAt").GetDateTime().Kind.ShouldBe(DateTimeKind.Utc);
        step.GetProperty("index").GetInt32().ShouldBe(0);
        step.GetProperty("file").GetString().ShouldBe("src/a.cs");
        step.GetProperty("side").GetString().ShouldBe("head");
        step.GetProperty("startLine").GetInt32().ShouldBe(40);
        step.GetProperty("endLine").GetInt32().ShouldBe(42);
        step.GetProperty("note").GetString().ShouldBe("First");
        step.GetProperty("code").GetString().ShouldBe("line 40\nline 41\nline 42");
        step.GetProperty("changed").GetBoolean().ShouldBeFalse();
        step.GetProperty("threadId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task DismissAnExplanation_AndSayNotFoundAfterwards()
    {
        var id = await ExplainAsync("First", 40, 42);

        var dismissed = await client.DeleteAsync($"{Base}/explanations/{id}", Ct);
        var again = await client.DeleteAsync($"{Base}/explanations/{id}", Ct);

        dismissed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetStringAsync($"{Base}/explanations", Ct)).ShouldBe("""{"explanations":[]}""");
    }

    [Fact]
    public async Task StartAThreadReplyingToAStep_WithTheNoteAsItsFirstComment()
    {
        var id = await ExplainAsync("Retries happen here", 40, 52);

        var created = await client.PostAsJsonAsync($"{Base}/explanations/{id}/steps/0/reply", new { body = "Why three times?" }, Ct);
        var listed = JsonDocument.Parse(await client.GetStringAsync($"{Base}/threads", Ct)).RootElement.GetProperty("threads");

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var comments = listed.EnumerateArray().ShouldHaveSingleItem().GetProperty("comments");
        comments[0].GetProperty("author").GetProperty("kind").GetString().ShouldBe("agent");
        comments[0].GetProperty("body").GetString().ShouldBe("Retries happen here");
        comments[1].GetProperty("body").GetString().ShouldBe("Why three times?");
        comments[1].GetProperty("state").GetString().ShouldBe("draft");
    }

    [Fact]
    public async Task ReturnNotFound_WhenReplyingToAnUnknownStep()
    {
        var id = await ExplainAsync("Retries happen here", 40, 52);

        var response = await client.PostAsJsonAsync($"{Base}/explanations/{id}/steps/4/reply", new { body = "Why?" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("error").GetString().ShouldBe("step-not-found");
    }

    [Fact]
    public async Task SendExplanationsUpdatedAndAgentPointed_WhenTheAgentExplainsAndPoints()
    {
        using var response = await client.GetAsync($"/api/events?review={fixture.Review.Id}", HttpCompletionOption.ResponseHeadersRead, Ct);
        using var stream = new StreamReader(await response.Content.ReadAsStreamAsync(Ct), Encoding.UTF8);
        (await stream.ReadLineAsync(Ct)).ShouldBe(": connected");

        var id = await ExplainAsync("A note", 1, 1);
        await fixture.Services.GetRequiredService<ReviewPointers>().PointAsync(fixture.Review, "src/a.cs", "head", 2, 3, Ct);

        var events = await ReadEventsAsync(stream, 3);
        var reviewId = fixture.Review.Id;
        events.ShouldBe([
            ("explanations-updated", $$"""{"reviewId":"{{reviewId}}","count":1}"""),
            ("agent-pointed", $$"""{"reviewId":"{{reviewId}}","kind":"explanation","file":null,"side":null,"startLine":null,"endLine":null,"explanationId":"{{id}}","title":"Retries"}"""),
            ("agent-pointed", $$"""{"reviewId":"{{reviewId}}","kind":"lines","file":"src/a.cs","side":"head","startLine":2,"endLine":3,"explanationId":null,"title":null}"""),
        ]);
    }

    private async Task<string> ExplainAsync(string note, int startLine, int endLine) =>
        (await fixture.Services.GetRequiredService<ReviewExplanations>().ExplainAsync(
            fixture.Review, "Retries", "How retries work.", [new ExplanationStepRequest("src/a.cs", startLine, endLine, "head", note)], Ct)).ExplanationId;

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

    [Fact]
    public async Task Finish_WithTheHumanReviewRequestFromTheBody()
    {
        var finished = await client.PostAsJsonAsync($"{Base}/finish", new { requestHumanReview = true }, Ct);
        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        finished.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await finished.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("requestHumanReview").GetBoolean().ShouldBeTrue();
        review.GetProperty("finished").GetProperty("requestHumanReview").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Finish_WithThePullRequestRequestFromTheBody()
    {
        var finished = await client.PostAsJsonAsync($"{Base}/finish", new { createPullRequest = true }, Ct);
        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        finished.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await finished.Content.ReadAsStringAsync(Ct)).RootElement;
        body.GetProperty("createPullRequest").GetBoolean().ShouldBeTrue();
        body.TryGetProperty("requestHumanReview", out _).ShouldBeFalse();
        review.GetProperty("finished").GetProperty("createPullRequest").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task FinishWithoutAHumanReviewRequest_WhenThereIsNoBody()
    {
        var finished = await client.PostAsync($"{Base}/finish", null, Ct);

        finished.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await finished.Content.ReadAsStringAsync(Ct);
        text.ShouldNotContain("requestHumanReview");
        text.ShouldNotContain("createPullRequest");
        (await fixture.StateAsync()).Finished.ShouldNotBeNull().Choices.ShouldBe(FinishChoices.None);
    }

    [Fact]
    public async Task RefuseAFinish_WhenTheBodyAsksForBothAHumanReviewAndANewPullRequest()
    {
        var finished = await client.PostAsJsonAsync($"{Base}/finish", new { requestHumanReview = true, createPullRequest = true }, Ct);

        finished.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await finished.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("error").GetString().ShouldBe("invalid-finish");
        (await fixture.StateAsync()).Finished.ShouldBeNull();
    }

    [Fact]
    public async Task Finish_WithTheReviewOutcomeFromTheBody()
    {
        var finished = await client.PostAsJsonAsync($"{Base}/finish", new { outcome = "approveWithComments" }, Ct);
        var review = JsonDocument.Parse(await client.GetStringAsync(Base, Ct)).RootElement;

        finished.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await finished.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("reviewOutcome").GetString()
            .ShouldBe("approveWithComments");
        review.GetProperty("finished").GetProperty("outcome").GetString().ShouldBe("approveWithComments");
    }

    [Fact]
    public async Task RefuseAFinish_WhenTheBodyAsksForAnOutcomeAndAHumanReview()
    {
        var finished = await client.PostAsJsonAsync($"{Base}/finish", new { requestHumanReview = true, outcome = "approve" }, Ct);

        finished.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await finished.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("error").GetString().ShouldBe("invalid-finish");
        (await fixture.StateAsync()).Finished.ShouldBeNull();
    }

    [Fact]
    public async Task RefuseAFinish_WhenTheOutcomeIsNotKnown()
    {
        var finished = await client.PostAsJsonAsync($"{Base}/finish", new { outcome = "reject" }, Ct);

        finished.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await fixture.StateAsync()).Finished.ShouldBeNull();
    }

    [Fact]
    public async Task RefuseAFinish_WhenTheBodyIsNotJson()
    {
        using var content = new StringContent("{ not json", Encoding.UTF8, "application/json");

        var finished = await client.PostAsync($"{Base}/finish", content, Ct);

        finished.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await fixture.StateAsync()).Finished.ShouldBeNull();
    }
}
