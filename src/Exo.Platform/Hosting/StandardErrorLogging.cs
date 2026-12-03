using Microsoft.Extensions.Logging;

namespace Exo.Platform.Hosting;

public static class StandardErrorLogging
{
    /// <summary>Sends every log to stderr, because stdout is reserved for the MCP protocol.</summary>
    public static ILoggingBuilder AddStandardErrorLogging(this ILoggingBuilder logging) =>
        logging
            .ClearProviders()
            .AddSimpleConsole(options => options.SingleLine = true)
            .AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace)
            .SetMinimumLevel(LogLevel.Information)
            .AddFilter("Microsoft", LogLevel.Warning)
            .AddFilter("System", LogLevel.Warning);
}
