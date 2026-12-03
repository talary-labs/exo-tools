using Exo.Platform.Conversations;
using Microsoft.Extensions.DependencyInjection;

namespace ExoRelease.Mcp;

/// <summary>Runs ExoRelease as an MCP server for an agent: the core tools every Exo tool has, plus the release tools.</summary>
public static class McpServerMode
{
    public static Task<int> RunAsync(CancellationToken cancellationToken) =>
        ExoHost.RunMcpAsync(
            services =>
            {
                services.AddExoRelease();
                services
                    .AddMcpServer(options => ExoHost.Describe(
                        options,
                        "exorelease",
                        Exo.Platform.Hosting.ToolUpdates.CurrentOf(typeof(McpServerMode).Assembly),
                        AgentSkill.LoopSummary))
                    .WithStdioServerTransport()
                    .WithTools<CoreTools>(ExoHost.McpJsonOptions)
                    .WithTools<ReleaseTools>(ExoHost.McpJsonOptions);
            },
            cancellationToken);
}
