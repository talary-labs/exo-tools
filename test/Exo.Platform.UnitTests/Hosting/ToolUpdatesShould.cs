using Exo.Platform.Hosting;

namespace Exo.Platform.UnitTests.Hosting;

public sealed class ToolUpdatesShould : IDisposable
{
    private const string Id = "Talary.ExoRelease";
    private readonly string folder = Directory.CreateTempSubdirectory("exo-packages-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task FindTheNewestVersionInAFolderOfPackages()
    {
        foreach (var name in new[] { $"{Id}.0.1.9.nupkg", $"{Id}.0.1.10.nupkg", $"{Id}.0.1.11-gabc1234.nupkg", "Talary.ExoCode.0.1.12.nupkg" })
        {
            await File.WriteAllTextAsync(Path.Combine(folder, name), "", TestContext.Current.CancellationToken);
        }

        (await ToolUpdates.NewestAsync(Id, folder, TestContext.Current.CancellationToken)).ShouldBe("0.1.10");
    }

    [Fact]
    public async Task SayNothing_WhenTheSourceCannotBeRead() =>
        (await ToolUpdates.NewestAsync(Id, Path.Combine(folder, "missing"), TestContext.Current.CancellationToken)).ShouldBeNull();

    [Theory]
    [InlineData("0.1.10", "0.1.9", true)]
    [InlineData("0.1.9", "0.1.9", false)]
    [InlineData("0.1.9", "0.1.10", false)]
    [InlineData("0.1.10", "0.1.9-g1a2b3c", true)]
    public void CompareVersionsAsNumbers(string candidate, string current, bool newer) =>
        ToolUpdates.IsNewer(candidate, current).ShouldBe(newer);

    [Fact]
    public void NameThePackageAfterTheToolsAssembly() =>
        ToolUpdates.PackageIdOf(typeof(ToolUpdates).Assembly).ShouldBe("Talary.Exo.Platform");
}
