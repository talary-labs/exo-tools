using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using ExoCode.Cli;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace ExoCode.Mcp;

/// <summary>Runs ExoCode as an MCP server for an agent.</summary>
public static class McpServerMode
{
    /// <summary>Serializes tool results in the camelCase shapes of the design.</summary>
    public static readonly JsonSerializerOptions JsonOptions = ExoHost.McpJsonOptions;

    /// <summary>Serves the review tools on stdin and stdout until the client disconnects.</summary>
    public static async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        // The transport writes to the raw stdout stream, so anything else printed through Console.Out lands on stderr.
        Console.SetOut(Console.Error);

        using var host = ExoCodeServices.BuildHost(services => services
            .AddMcpServer(ConfigureServer)
            .WithStdioServerTransport()
            .WithTools<ReviewTools>(JsonOptions));
        await host.RunAsync(cancellationToken);
        return 0;
    }

    public static void ConfigureServer(ModelContextProtocol.Server.McpServerOptions options)
    {
        ExoHost.Describe(
            options,
            "exocode",
            Exo.Platform.Hosting.ToolUpdates.CurrentOf(typeof(McpServerMode).Assembly),
            AgentSkill.LoopSummary);
    }
}
