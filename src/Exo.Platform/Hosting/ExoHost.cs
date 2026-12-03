using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Exo.Platform.Hosting;

/// <summary>Builds the process that runs one Exo tool: its services, and its MCP server on stdio.</summary>
public static class ExoHost
{
    /// <summary>Serializes tool results in camelCase, with enums as camelCase strings.</summary>
    public static readonly JsonSerializerOptions McpJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        TypeInfoResolver = JsonTypeInfoResolver.Combine(McpJsonUtilities.DefaultOptions.TypeInfoResolver, new DefaultJsonTypeInfoResolver()),
    };

    /// <summary>A host for the tool's services that logs to stderr only.</summary>
    public static IHost Build(Action<IServiceCollection> configureServices)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Logging.AddStandardErrorLogging();
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(5));
        builder.Services.TryAddTimeProvider();
        configureServices(builder.Services);
        return builder.Build();
    }

    /// <summary>The MCP server's name, version and the instructions the agent reads first.</summary>
    public static void Describe(McpServerOptions options, string name, string version, string instructions)
    {
        options.ServerInfo = new Implementation { Name = name, Version = version };
        options.ServerInstructions = instructions;
    }

    /// <summary>
    /// Serves the tool's MCP server on stdin and stdout until the client disconnects. Nothing else may write to stdout,
    /// so console output is sent to stderr first.
    /// </summary>
    public static async Task<int> RunMcpAsync(Action<IServiceCollection> configureServices, CancellationToken cancellationToken)
    {
        Console.SetOut(Console.Error);
        using var host = Build(configureServices);
        await host.RunAsync(cancellationToken);
        return 0;
    }

    private static void TryAddTimeProvider(this IServiceCollection services)
    {
        if (services.All(service => service.ServiceType != typeof(TimeProvider)))
        {
            services.AddSingleton(TimeProvider.System);
        }
    }
}
