using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewIdOnThisPlatformShould : IDisposable
{
    private readonly TempFolder temp = new();

    public static bool IsWindows => OperatingSystem.IsWindows();

    public static bool IsMacOS => OperatingSystem.IsMacOS();

    public void Dispose() => temp.Dispose();

    [Fact(Skip = "Windows only", SkipUnless = nameof(IsWindows))]
    public async Task FindTheSameReview_WhenTheRepoPathDiffersOnlyInCase()
    {
        // Arrange
        var repo = TestRepo.Init(temp.Combine("App"));

        // Act
        var upper = await RepoReader.LocateAsync(repo.Root.ToUpperInvariant(), Ct);
        var lower = await RepoReader.LocateAsync(repo.Root.ToLowerInvariant(), Ct);

        // Assert
        ReviewId.For(upper.Root, "feature/x").ShouldBe(ReviewId.For(lower.Root, "feature/x"));
    }

    [Fact(Skip = "macOS only", SkipUnless = nameof(IsMacOS))]
    public async Task FindTheSameReview_ThroughTmpAndItsResolvedPrivateTmp()
    {
        // Arrange
        var folder = Path.Join("/tmp", $"exocode-tests-{Guid.NewGuid():N}"[..24]);
        try
        {
            TestRepo.Init(folder);

            // Act
            var throughLink = await RepoReader.LocateAsync(folder, Ct);
            var resolved = await RepoReader.LocateAsync(Path.Join("/private", folder), Ct);

            // Assert
            ReviewId.For(throughLink.Root, "feature/x").ShouldBe(ReviewId.For(resolved.Root, "feature/x"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact(Skip = "macOS and Linux only", SkipWhen = nameof(IsWindows))]
    public async Task KeepForwardSlashRoots_OnMacOSAndLinux()
    {
        // Arrange
        var repo = TestRepo.Init(temp.Combine("app"));

        // Act
        var location = await RepoReader.LocateAsync(repo.Root, Ct);

        // Assert
        location.Root.ShouldStartWith("/");
        location.Root.ShouldNotContain("\\");
    }
}
