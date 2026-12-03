namespace ExoCode.Web;

/// <summary>The web server session of ExoCode, whose page shell lives under <c>/reviews</c>.</summary>
public static class ReviewSession
{
    public const string ToolName = "exocode";

    public static readonly IReadOnlyList<string> ShellPaths = ["/reviews"];

    public static ServerSession Create() => new(ToolName, ShellPaths);

    public static ServerSession Create(string token) => new(ToolName, token, ShellPaths);
}
