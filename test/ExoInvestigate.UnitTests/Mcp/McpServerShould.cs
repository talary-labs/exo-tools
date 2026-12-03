using System.IO.Pipelines;
using System.Text.Json;
using Exo.Platform.Hosting;
using Exo.Platform.Processes;
using ExoInvestigate.Investigations;
using ExoInvestigate.Kql;
using ExoInvestigate.Mcp;
using ExoInvestigate.UnitTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NSubstitute;

namespace ExoInvestigate.UnitTests.Mcp;

/// <summary>Drives the ExoInvestigate MCP server in process over a pair of pipes, as a client would over stdio.</summary>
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
        host = ExoInvestigateServices.BuildHost(services => services
            .AddSingleton(new InsightsOptions { ToolFolder = stateDir, SessionId = "session-a" })
            .AddSingleton<IKqlClient>(new FakeKql())
            .AddSingleton(Substitute.For<IBrowserLauncher>())
            .AddMcpServer(options => ExoHost.Describe(options, "exoinvestigate", "0.0.0", AgentSkill.LoopSummary))
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
            .WithTools<CoreTools>(ExoHost.McpJsonOptions)
            .WithTools<InsightsTools>(ExoHost.McpJsonOptions));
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
    public async Task ListTheCoreToolsAndTheInvestigationTools()
    {
        var tools = (await client.ListToolsAsync(cancellationToken: Ct)).Select(t => t.Name).ToList();

        tools.ShouldBe(
            [
                "wait_for_feedback", "reply_in_thread", "set_item_status", "get_selection", "close_session",
                "open_investigation", "set_scope", "confirm_scope", "widen_time_range", "run_query", "get_rows", "add_evidence",
                "add_case", "update_case", "add_finding", "update_finding", "set_overview", "set_phase", "add_timeline_event",
                "set_chart", "set_report_section", "save_query", "propose_next_steps", "mark_next_step_done", "get_investigation",
            ],
            ignoreOrder: true);
    }

    [Fact]
    public void GiveTheAgentTheLoopAndTheRulesFirst() =>
        client.ServerInstructions.ShouldNotBeNull().ShouldContain("No claim without proof");

    [Fact]
    public async Task RunNoQuery_UntilTheDeveloperConfirmsTheScope_ThenGiveASummaryAndChosenRows()
    {
        var opened = await Call("open_investigation", new() { ["title"] = "Dead-lettered customs callback", ["kind"] = "individualCase" });
        var id = opened.GetProperty("investigationId").GetString()!;
        var scope = await Call("set_scope", new() { ["investigationId"] = id, ["environment"] = "stg", ["service"] = "Contoso.Crews.Boarding" });
        var version = scope.GetProperty("scope").GetProperty("version").GetInt32();
        var query = new Dictionary<string, object?> { ["investigationId"] = id, ["title"] = "Events", ["kql"] = "AppEvents | where TimeGenerated > ago(1h)" };

        var refused = await client.CallToolAsync("run_query", query, cancellationToken: Ct);
        var confirmed = await client.CallToolAsync("confirm_scope", new Dictionary<string, object?> { ["investigationId"] = id, ["developerWords"] = "yes, go ahead", ["scopeVersion"] = version }, cancellationToken: Ct);
        var result = await Call("run_query", query);

        refused.IsError.ShouldBe(true);
        Text(refused).ShouldContain("has not confirmed the scope");
        Text(confirmed).ShouldContain("You may run queries now");
        result.GetProperty("rowCount").GetInt32().ShouldBe(196);
        result.GetProperty("rows").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("summary").GetProperty("keyColumns").GetArrayLength().ShouldBeGreaterThan(0);
        result.GetProperty("sample").GetArrayLength().ShouldBeInRange(1, Sampling.DefaultSampleSize);
        result.GetProperty("note").GetString().ShouldBe(Sampling.SampleNote);
        result.GetProperty("header").GetString().ShouldStartWith("investigation: Dead-lettered customs callback");
    }

    [Fact]
    public async Task RefuseToConfirmAFindingForTheDeveloper()
    {
        var opened = await Call("open_investigation", new() { ["title"] = "Callbacks", ["kind"] = "systemWide" });
        var finding = await Call("add_finding", new() { ["investigationId"] = opened.GetProperty("investigationId").GetString(), ["statement"] = "Callbacks fail after close" });

        var refused = await client.CallToolAsync("update_finding", new Dictionary<string, object?> { ["findingId"] = finding.GetProperty("id").GetString(), ["status"] = "confirmed" }, cancellationToken: Ct);

        refused.IsError.ShouldBe(true);
        Text(refused).ShouldContain("Only the developer confirms or rejects a finding");
    }

    private async Task<JsonElement> Call(string tool, Dictionary<string, object?> arguments)
    {
        var result = await client.CallToolAsync(tool, arguments, cancellationToken: Ct);
        result.IsError.ShouldNotBe(true, Text(result));
        return result.StructuredContent is { } structured ? structured.Clone() : JsonDocument.Parse(Text(result)).RootElement.Clone();
    }

    private static string Text(CallToolResult result) => string.Join(" ", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
}
