using ExoCode.Reviews;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewIdShould
{
    [Fact]
    public void BeTwelveHexCharactersOfTheShaOneOfRootAndBranch()
    {
        var id = ReviewId.For("C:/dev/app", "feature/x", caseInsensitivePaths: true);

        id.ShouldBe(Convert.ToHexStringLower(System.Security.Cryptography.SHA1.HashData("c:/dev/app|feature/x"u8))[..12]);
        id.Length.ShouldBe(12);
    }

    [Fact]
    public void StayTheSame_WhenTheSameBranchIsOpenedAgain() =>
        ReviewId.For("C:/dev/app", "feature/x").ShouldBe(ReviewId.For("C:/dev/app", "feature/x"));

    [Fact]
    public void IgnoreSlashDirectionAndRootCase_OnWindows() =>
        ReviewId.For(@"C:\Dev\App\", "feature/x", caseInsensitivePaths: true)
            .ShouldBe(ReviewId.For("c:/dev/app", "feature/x", caseInsensitivePaths: true));

    [Fact]
    public void KeepRootCase_WhenPathsAreCaseSensitive() =>
        ReviewId.For("/src/App", "feature/x", caseInsensitivePaths: false)
            .ShouldNotBe(ReviewId.For("/src/app", "feature/x", caseInsensitivePaths: false));

    [Fact]
    public void Differ_ForDifferentBranches() =>
        ReviewId.For("C:/dev/app", "feature/x").ShouldNotBe(ReviewId.For("C:/dev/app", "feature/y"));
}
