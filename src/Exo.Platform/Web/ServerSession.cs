using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Exo.Platform.Web;

/// <summary>The secret token, bound port and page shell paths of one tool's web server run.</summary>
/// <param name="toolName">The tool's lower-case name, such as <c>exocode</c>; it keeps each tool's cookie apart.</param>
/// <param name="shellPaths">Path prefixes of the page shell, which hold no tool data and open without the token.</param>
public sealed class ServerSession(string toolName, string token, IReadOnlyList<string> shellPaths)
{
    public const string HeaderName = "X-Exo-Token";
    public const string QueryName = "token";

    public ServerSession(string toolName, IReadOnlyList<string> shellPaths)
        : this(toolName, Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)), shellPaths)
    {
    }

    public string ToolName { get; } = toolName;

    public string Token { get; } = token;

    public IReadOnlyList<string> ShellPaths { get; } = [.. shellPaths, "/assets"];

    /// <summary>The port the server listens on; zero until it has started.</summary>
    public int Port { get; set; }

    /// <summary>Named after the tool and the port, because browsers share cookies across ports and each server has its own token.</summary>
    public string CookieName => $"{ToolName}_token_{Port}";

    public TimeSpan KeepAliveInterval { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Compares in constant time so the token cannot be guessed from response timings.</summary>
    public bool IsToken(string? candidate) =>
        candidate is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), Encoding.UTF8.GetBytes(Token));
}
