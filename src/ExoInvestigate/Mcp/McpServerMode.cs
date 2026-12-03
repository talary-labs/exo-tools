using Exo.Platform.Conversations;
using Microsoft.Extensions.DependencyInjection;

namespace ExoInvestigate.Mcp;

/// <summary>Runs ExoInvestigate as an MCP server for an agent: the core tools every Exo tool has, plus the investigation tools.</summary>
public static class McpServerMode
{
    public static Task<int> RunAsync(CancellationToken cancellationToken) =>
        ExoHost.RunMcpAsync(
            services =>
            {
                services.AddExoInvestigate();
                services
                    .AddMcpServer(options => ExoHost.Describe(
                        options,
                        "exoinvestigate",
                        Exo.Platform.Hosting.ToolUpdates.CurrentOf(typeof(McpServerMode).Assembly),
                        AgentSkill.LoopSummary))
                    .WithStdioServerTransport()
                    .WithTools<CoreTools>(ExoHost.McpJsonOptions)
                    .WithTools<InsightsTools>(ExoHost.McpJsonOptions);
            },
            cancellationToken);
}
