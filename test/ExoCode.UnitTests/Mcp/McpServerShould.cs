using System.Collections.Concurrent;
using System.IO.Pipelines;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using ExoCode.Cli;
using ExoCode.Mcp;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NSubstitute;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Mcp;

/// <summary>Drives the MCP server in process over a pair of pipes, as a client would over stdio.</summary>
public sealed class McpServerShould : IAsyncLifetime
{
    private readonly TempFolder temp = new();
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 10, 15, 10, 0, 0, TimeSpan.Zero));
    private readonly Pipe clientToServer = new();
    private readonly Pipe serverToClient = new();
    private IHost host = null!;
    private McpClient client = null!;

    public async ValueTask InitializeAsync()
    {
        var server = Substitute.For<IReviewServer>();
        server.ReviewUrl(Arg.Any<string>()).Returns(call => new Uri($"http://127.0.0.1:5173/reviews/{call.Arg<string>()}?token=test"));
        server.Port.Returns(5173);

        host = ExoCodeServices.BuildHost(services => services
            .AddSingleton(server)
            .AddSingleton(Substitute.For<IBrowserLauncher>())
            .AddSingleton<TimeProvider>(time)
            .AddMcpServer(McpServerMode.ConfigureServer)
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
            .WithTools<ReviewTools>(McpServerMode.JsonOptions));
        await host.StartAsync(Ct);

        client = await McpClient.CreateAsync(
            new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()),
            cancellationToken: Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await client.DisposeAsync();
        await host.StopAsync(CancellationToken.None);
        host.Dispose();
        temp.Dispose();
    }

    [Fact]
    public async Task ListTheReviewTools()
    {
        var tools = await client.ListToolsAsync(cancellationToken: Ct);

        tools.Select(tool => tool.Name).Order().ShouldBe(
            ["close_review", "explain", "get_review_status", "open_review", "point_at", "refresh_review", "reply_to_comment", "wait_for_feedback"]);
        var open = tools.Single(tool => tool.Name == "open_review").ProtocolTool;
        var schema = JsonSerializer.Serialize(open.InputSchema);
        schema.ShouldContain("\"repoPath\"");
        schema.ShouldContain("\"base\"");
        open.OutputSchema.ShouldNotBeNull();
    }

    [Fact]
    public async Task OpenAReviewAndHandOverFeedback_WithProgressWhileWaiting()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();

        var opened = Structured(await client.CallToolAsync(
            "open_review", new Dictionary<string, object?> { ["repoPath"] = repo.Root }, cancellationToken: Ct));
        var reviewId = opened.GetProperty("reviewId").GetString()!;
        opened.GetProperty("branch").GetString().ShouldBe("feature");
        opened.GetProperty("fileCount").GetInt32().ShouldBe(1);
        opened.GetProperty("pullRequest").ValueKind.ShouldBe(JsonValueKind.Null);

        var progress = new ProgressLog();
        var wait = client.CallToolAsync(
            "wait_for_feedback",
            new Dictionary<string, object?> { ["reviewId"] = reviewId, ["timeoutSec"] = 600 },
            progress,
            cancellationToken: Ct).AsTask();
        var review = host.Services.GetRequiredService<ReviewRegistry>().Find(reviewId)!;
        for (var step = 0; step < 500 && progress.Reports.IsEmpty; step++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(10, Ct);
        }

        var comments = host.Services.GetRequiredService<ReviewComments>();
        await comments.CreateThreadAsync(review, new NewThread("src/a.cs", "head", 1, 1, "Name the field"), Ct);
        await comments.SendAsync(review, Ct);
        var feedback = Structured(await wait.WaitAsync(TimeSpan.FromSeconds(10), Ct));

        progress.Reports.ShouldNotBeEmpty();
        progress.Reports.First().Total.ShouldBe(600);
        feedback.GetProperty("status").GetString().ShouldBe("feedback");
        var comment = feedback.GetProperty("comments")[0];
        comment.GetProperty("file").GetString().ShouldBe("src/a.cs");
        comment.GetProperty("side").GetString().ShouldBe("head");
        comment.GetProperty("lines").EnumerateArray().Select(line => line.GetInt32()).ShouldBe([1, 1]);
        comment.GetProperty("code").GetString().ShouldBe("class A { int x; }");
        comment.GetProperty("replyTo").ValueKind.ShouldBe(JsonValueKind.Null);
        feedback.TryGetProperty("waitedSec", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task PointAtLinesAndExplainCode_AndGiveTheLinkPatternOnOpen()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A {\n  int x;\n}\n").Commit();
        var opened = Structured(await client.CallToolAsync(
            "open_review", new Dictionary<string, object?> { ["repoPath"] = repo.Root }, cancellationToken: Ct));
        var reviewId = opened.GetProperty("reviewId").GetString()!;

        var pointed = Structured(await client.CallToolAsync(
            "point_at",
            new Dictionary<string, object?> { ["reviewId"] = reviewId, ["file"] = "src/a.cs", ["startLine"] = 2, ["endLine"] = 3 },
            cancellationToken: Ct));
        var explained = Structured(await client.CallToolAsync(
            "explain",
            new Dictionary<string, object?>
            {
                ["reviewId"] = reviewId,
                ["title"] = "The field",
                ["summary"] = "Where x lives.",
                ["steps"] = new object[] { new Dictionary<string, object?> { ["file"] = "src/a.cs", ["startLine"] = 2, ["note"] = "The field." } },
            },
            cancellationToken: Ct));

        opened.GetProperty("pointerLinkPattern").GetString()
            .ShouldBe($"http://127.0.0.1:5173/reviews/{reviewId}?file={{path}}&lines={{start}}-{{end}}&side=head");
        opened.GetProperty("pageOpen").GetBoolean().ShouldBeFalse();
        pointed.GetProperty("url").GetString().ShouldBe($"http://127.0.0.1:5173/reviews/{reviewId}?file=src/a.cs&lines=2-3&side=head");
        pointed.GetProperty("pageOpen").GetBoolean().ShouldBeFalse();
        explained.GetProperty("explanationId").GetString().ShouldStartWith("x_");
        explained.GetProperty("links").EnumerateArray().Single().GetString()
            .ShouldBe($"http://127.0.0.1:5173/reviews/{reviewId}?file=src/a.cs&lines=2&side=head");
    }

    [Fact]
    public void DescribeExplainingAndPointingInTheServerInstructions()
    {
        var instructions = client.ServerInstructions.ShouldNotBeNull();

        instructions.ShouldContain("call explain");
        instructions.ShouldContain("point_at");
        instructions.ShouldContain("pointerLinkPattern");
        instructions.ShouldContain("pageOpen");
    }

    [Fact]
    public async Task ReturnAToolError_ForAnUnknownReview()
    {
        var result = await client.CallToolAsync(
            "get_review_status", new Dictionary<string, object?> { ["reviewId"] = "000000000000" }, cancellationToken: Ct);

        result.IsError.ShouldBe(true);
        result.Content.OfType<TextContentBlock>().ShouldHaveSingleItem().Text
            .ShouldEndWith("Review 000000000000 is not open in this ExoCode session. Call open_review first.");
    }

    private static JsonElement Structured(CallToolResult result)
    {
        result.IsError.ShouldNotBe(true, string.Join(' ', result.Content.OfType<TextContentBlock>().Select(block => block.Text)));
        return JsonDocument.Parse(JsonSerializer.Serialize(result.StructuredContent)).RootElement;
    }

    private sealed class ProgressLog : IProgress<ProgressNotificationValue>
    {
        public ConcurrentQueue<ProgressNotificationValue> Reports { get; } = new();

        public void Report(ProgressNotificationValue value) => Reports.Enqueue(value);
    }
}
