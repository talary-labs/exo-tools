namespace Exo.Platform.Processes;

/// <summary>Finds command-line tools such as git and az on this machine.</summary>
public static class ExecutableSearch
{
    /// <summary>Homebrew folders searched on macOS after <c>PATH</c>, which is short when a client starts from the Dock.</summary>
    public static readonly IReadOnlyList<string> MacFallbackFolders = ["/opt/homebrew/bin", "/usr/local/bin"];

    /// <summary>The <c>PATH</c> to search: <paramref name="pathVariable"/>, plus the Homebrew folders on macOS.</summary>
    public static string SearchPath(string? pathVariable, bool isMacOS)
    {
        if (!isMacOS)
        {
            return pathVariable ?? "";
        }

        var folders = (pathVariable ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries).ToList();
        folders.AddRange(MacFallbackFolders.Where(folder => !folders.Contains(folder)));
        return string.Join(':', folders);
    }

    /// <summary>The full path of <paramref name="name"/> on a macOS or Linux search path, or null when it is not there.</summary>
    public static string? FindOnUnix(string name, string searchPath, Func<string, bool> fileExists) =>
        searchPath
            .Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => $"{folder.TrimEnd('/')}/{name}")
            .FirstOrDefault(fileExists);

    /// <summary>What to start for <paramref name="name"/> here: the bare name on Windows or when not found, else its full path.</summary>
    public static string ForThisMachine(string name)
    {
        if (OperatingSystem.IsWindows())
        {
            return name;
        }

        var searchPath = SearchPath(Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsMacOS());
        return FindOnUnix(name, searchPath, File.Exists) ?? name;
    }
}
