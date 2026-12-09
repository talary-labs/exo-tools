using ModelContextProtocol;

namespace Exo.Platform.Hosting;

/// <summary>Turns a fault inside a tool into an error the agent can read; the server alone would hide its reason.</summary>
public static class ToolFailure
{
    public static bool IsUnexpected(Exception exception) =>
        exception is not (McpException or OperationCanceledException or ExoException);

    public static McpException Unexpected(Exception exception) =>
        new($"Unexpected error: {exception.Message} ({exception.GetType().Name})", exception);
}
