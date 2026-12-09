using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Exo.Platform.Processes;

public interface IBrowserLauncher
{
    /// <summary>
    /// Opens the address with the <c>BROWSER</c> command when it is set, else in the default browser; failures are
    /// logged, not thrown.
    /// </summary>
    void Open(Uri address);
}

public sealed class BrowserLauncher(ILogger<BrowserLauncher> logger) : IBrowserLauncher
{
    /// <summary>The program that opens an address on macOS, where it always ships in this folder.</summary>
    public const string MacOpen = "/usr/bin/open";

    /// <summary>The program that opens an address on macOS and Linux.</summary>
    public static string LauncherForThisMachine() =>
        OperatingSystem.IsMacOS() ? MacOpen : ExecutableSearch.ForThisMachine("xdg-open");

    public void Open(Uri address)
    {
        var browser = Environment.GetEnvironmentVariable(BrowserCommand.Variable);
        var fromVariable = BrowserCommand.FromVariable(browser, address, OperatingSystem.IsWindows(), File.Exists);
        if (fromVariable is not null)
        {
            var failure = TryStart(fromVariable);
            if (failure is null)
            {
                return;
            }

            logger.LogWarning(failure, "Could not run {Variable} ({Browser}); opening the default browser instead", BrowserCommand.Variable, browser);
        }

        var defaultFailure = TryStart(DefaultBrowser(address));
        if (defaultFailure is not null)
        {
            logger.LogWarning(defaultFailure, "Could not open the browser; open the printed address by hand");
        }
    }

    private static ProcessStartInfo DefaultBrowser(Uri address) =>
        OperatingSystem.IsWindows()
            ? new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true }
            : new ProcessStartInfo(LauncherForThisMachine(), [address.AbsoluteUri]);

    /// <summary>Starts the process without waiting for it, returning why it could not start, or null.</summary>
    internal static Exception? TryStart(ProcessStartInfo startInfo)
    {
        // A launcher that inherited stdout could corrupt the MCP protocol stream, so its output is read and dropped.
        if (!startInfo.UseShellExecute)
        {
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            startInfo.RedirectStandardInput = true;
        }

        try
        {
            using var process = Process.Start(startInfo);
            if (process is not null && !startInfo.UseShellExecute)
            {
                process.OutputDataReceived += (_, _) => { };
                process.ErrorDataReceived += (_, _) => { };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }

            return null;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return exception;
        }
    }
}
