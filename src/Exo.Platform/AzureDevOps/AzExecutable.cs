namespace Exo.Platform.AzureDevOps;

/// <summary>How to start the Azure CLI: the program and the arguments that go before the az arguments.</summary>
/// <param name="Utf8">True when the output keeps characters outside the console code page.</param>
public sealed record AzExecutable(string FileName, IReadOnlyList<string> LeadingArguments, bool Utf8);

public static class AzExecutableResolver
{
    /// <summary>
    /// Finds the Azure CLI on <paramref name="pathVariable"/>. On Windows the Python next to <c>az.cmd</c> is
    /// preferred: it returns UTF-8 and keeps cmd.exe from re-parsing the arguments.
    /// </summary>
    public static AzExecutable? Resolve(bool isWindows, string? pathVariable, Func<string, bool> fileExists)
    {
        var folders = (pathVariable ?? "")
            .Split(isWindows ? ';' : ':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"'))
            .Where(folder => folder.Length > 0);

        foreach (var folder in folders)
        {
            if (!isWindows)
            {
                var az = $"{folder.TrimEnd('/')}/az";
                if (fileExists(az))
                {
                    return new AzExecutable(az, [], Utf8: true);
                }

                continue;
            }

            // Windows paths are built by hand, so the result is the same whichever system runs this.
            var trimmed = folder.TrimEnd('\\', '/');
            var azCmd = $@"{trimmed}\az.cmd";
            if (!fileExists(azCmd))
            {
                continue;
            }

            var parent = trimmed.LastIndexOfAny(['\\', '/']);
            var python = parent <= 0 ? null : $@"{trimmed[..parent]}\python.exe";
            return python is not null && fileExists(python)
                ? new AzExecutable(python, ["-X", "utf8", "-IBm", "azure.cli"], Utf8: true)
                : new AzExecutable(azCmd, [], Utf8: false);
        }

        return null;
    }

    /// <summary>Resolves against this machine's <c>PATH</c>, plus the Homebrew folders on macOS.</summary>
    public static AzExecutable? ResolveForThisMachine() =>
        Resolve(
            OperatingSystem.IsWindows(),
            ExecutableSearch.SearchPath(Environment.GetEnvironmentVariable("PATH"), OperatingSystem.IsMacOS()),
            File.Exists);
}
