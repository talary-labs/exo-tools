using System.Diagnostics;

namespace Exo.Platform.Processes;

public interface IFolderOpener
{
    /// <summary>Shows the folder in the computer's file manager; returns why it could not, or null.</summary>
    string? Open(string folder);
}

public sealed class FolderOpener : IFolderOpener
{
    public string? Open(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return $"The folder {folder} is not there.";
        }

        return BrowserLauncher.TryStart(StartInfoFor(Path.GetFullPath(folder), OperatingSystem.IsWindows()))?.Message;
    }

    /// <summary>How to start the file manager on an absolute folder path.</summary>
    internal static ProcessStartInfo StartInfoFor(string path, bool windows)
    {
        if (!windows)
        {
            return new ProcessStartInfo(BrowserLauncher.LauncherForThisMachine(), [path]);
        }

        // Explorer by its full path, as a bare name also finds a file in the current folder. Quoted by hand, as Explorer
        // splits an unquoted path at a comma.
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        return new ProcessStartInfo(explorer) { Arguments = $"\"{path}\"" };
    }
}
