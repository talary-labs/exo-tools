using Exo.Platform.Processes;
using Exo.Platform.AzureDevOps;

namespace Exo.Platform.UnitTests.Processes;

public sealed class ExecutableSearchShould
{
    [Fact]
    public void AddTheHomebrewFolders_OnMacOS() =>
        ExecutableSearch.SearchPath("/usr/bin:/bin", isMacOS: true).ShouldBe("/usr/bin:/bin:/opt/homebrew/bin:/usr/local/bin");

    [Fact]
    public void NotRepeatAHomebrewFolder_AlreadyOnThePath() =>
        ExecutableSearch.SearchPath("/usr/local/bin:/usr/bin", isMacOS: true).ShouldBe("/usr/local/bin:/usr/bin:/opt/homebrew/bin");

    [Fact]
    public void SearchTheHomebrewFolders_WhenThePathIsMissing() =>
        ExecutableSearch.SearchPath(null, isMacOS: true).ShouldBe("/opt/homebrew/bin:/usr/local/bin");

    [Fact]
    public void LeaveThePathAlone_ElsewhereThanMacOS() =>
        ExecutableSearch.SearchPath(@"C:\Windows;C:\Git\cmd", isMacOS: false).ShouldBe(@"C:\Windows;C:\Git\cmd");

    [Fact]
    public void FindGitInHomebrew_WhenAClientStartedFromTheDockPassesAShortPath()
    {
        // Arrange
        HashSet<string> files = ["/opt/homebrew/bin/git"];
        var searchPath = ExecutableSearch.SearchPath("/usr/bin:/bin", isMacOS: true);

        // Act
        var git = ExecutableSearch.FindOnUnix("git", searchPath, files.Contains);

        // Assert
        git.ShouldBe("/opt/homebrew/bin/git");
    }

    [Fact]
    public void PreferThePath_OverTheHomebrewFolders()
    {
        // Arrange
        HashSet<string> files = ["/usr/bin/git", "/opt/homebrew/bin/git"];

        // Act
        var git = ExecutableSearch.FindOnUnix("git", ExecutableSearch.SearchPath("/usr/bin", isMacOS: true), files.Contains);

        // Assert
        git.ShouldBe("/usr/bin/git");
    }

    [Fact]
    public void FindAzInHomebrew_WithoutTheWindowsOnlyRunner()
    {
        // Arrange
        HashSet<string> files = ["/usr/local/bin/az"];

        // Act
        var az = AzExecutableResolver.Resolve(
            isWindows: false, ExecutableSearch.SearchPath("/usr/bin", isMacOS: true), files.Contains);

        // Assert
        az.ShouldNotBeNull();
        az.FileName.ShouldBe("/usr/local/bin/az");
        az.LeadingArguments.ShouldBeEmpty();
    }

    [Fact]
    public void FindNothing_WhenTheToolIsNowhere() =>
        ExecutableSearch.FindOnUnix("git", "/usr/bin:/opt/homebrew/bin", _ => false).ShouldBeNull();
}
