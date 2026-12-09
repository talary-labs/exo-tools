using Exo.Platform.Processes;

namespace Exo.Platform.UnitTests.Processes;

public sealed class FolderOpenerShould
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    [Fact]
    public void SayTheFolderIsNotThere_AndStartNothing_WhenItIsMissing()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        new FolderOpener().Open(missing).ShouldBe($"The folder {missing} is not there.");
    }

    [Fact]
    public void RefuseAFile()
    {
        var file = Path.GetTempFileName();
        try
        {
            new FolderOpener().Open(file).ShouldBe($"The folder {file} is not there.");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact(SkipUnless = nameof(IsWindows), Skip = "The Windows folder is only known on Windows.")]
    public void StartExplorerFromTheWindowsFolder_WithTheQuotedPath_OnWindows()
    {
        var start = FolderOpener.StartInfoFor(@"C:\dev\app,v2", windows: true);

        Path.IsPathFullyQualified(start.FileName).ShouldBeTrue();
        start.FileName.ShouldEndWith(@"\explorer.exe");
        start.Arguments.ShouldBe("\"C:\\dev\\app,v2\"");
        start.ArgumentList.ShouldBeEmpty();
    }

    [Fact]
    public void GiveTheLauncherThePathAsOneArgument_OffWindows()
    {
        var start = FolderOpener.StartInfoFor("/home/me/my app", windows: false);

        start.FileName.ShouldBe(BrowserLauncher.LauncherForThisMachine());
        start.ArgumentList.ShouldBe(["/home/me/my app"]);
    }
}
