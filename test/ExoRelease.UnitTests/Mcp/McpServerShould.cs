using System.IO.Pipelines;
using ExoRelease.Mcp;
using ExoRelease.Release;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Exo.Platform.Hosting;
using Exo.Platform.Processes;
using NSubstitute;

namespace ExoRelease.UnitTests.Mcp;

/// <summary>Drives the ExoRelease MCP server in process over a pair of pipes, as a client would over stdio.</summary>
public sealed class McpServerShould : IAsyncLifetime
{
    private readonly string stateDir = Path.Combine(Path.GetTempPath(), "exo-tests", Guid.NewGuid().ToString("N")[..8]);
    private readonly Pipe clientToServer = new();
    private readonly Pipe serverToClient = new();
    private IHost host = null!;
    private McpClient client = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        host = ExoReleaseServices.BuildHost(services => services
            .AddSingleton(new ReleaseOptions { ToolFolder = stateDir, SessionId = "session-a" })
            .AddSingleton(Substitute.For<IBrowserLauncher>())
            .AddMcpServer(options => ExoHost.Describe(options, "exorelease", "0.0.0", AgentSkill.LoopSummary))
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
            .WithTools<CoreTools>(ExoHost.McpJsonOptions)
            .WithTools<ReleaseTools>(ExoHost.McpJsonOptions));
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
        if (Directory.Exists(stateDir))
        {
            Directory.Delete(stateDir, recursive: true);
        }
    }

    [Fact]
    public async Task ListTheCoreToolsAndTheReleaseTools()
    {
        var tools = (await client.ListToolsAsync(cancellationToken: Ct)).Select(t => t.Name).ToList();

        tools.ShouldBe(
            [
                "wait_for_feedback", "reply_in_thread", "set_item_status", "get_selection", "close_session",
                "open_release", "list_pipelines", "watch_change", "get_watch_status", "propose_follow_ups",
                "mark_follow_up_done", "classify_failure", "get_stage_log", "stop_watch",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public void GiveTheAgentTheLoopAndTheRulesFirst()
    {
        client.ServerInstructions.ShouldNotBeNull().ShouldContain("Never approve a deployment");
    }

    [Fact]
    public async Task SayPlainlyWhenAWatchDoesNotExist()
    {
        var result = await client.CallToolAsync("get_watch_status", new Dictionary<string, object?> { ["watchId"] = "w-missing" }, cancellationToken: Ct);

        result.IsError.ShouldBe(true);
        string.Join(" ", result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text)).ShouldContain("There is no watch w-missing");
    }

    [Fact]
    public async Task TakeACallThatLeavesOutTheOptionalArguments()
    {
        var tools = await client.ListToolsAsync(cancellationToken: Ct);
        var stageLog = tools.Single(t => t.Name == "get_stage_log").ProtocolTool.InputSchema;

        var required = stageLog.GetProperty("required").EnumerateArray().Select(r => r.GetString()).ToList();

        required.ShouldBe(["repoId", "stageKey"], ignoreOrder: true);
    }

    [Fact]
    public async Task SayPendingWhenNothingWaitsForTheAgent()
    {
        var result = await client.CallToolAsync("wait_for_feedback", new Dictionary<string, object?> { ["timeoutSec"] = 10 }, cancellationToken: Ct);

        result.IsError.ShouldNotBe(true);
    }
}
