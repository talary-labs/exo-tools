using ExoInvestigate.Investigations;

namespace ExoInvestigate.UnitTests.Investigations;

public sealed class InsightsOptionsShould : IDisposable
{
    private readonly string parent = Directory.CreateTempSubdirectory("exo-options-").FullName;

    public void Dispose() => Directory.Delete(parent, recursive: true);

    [Fact]
    public void KeepInvestigationsSavedUnderTheOldName()
    {
        var legacy = Directory.CreateDirectory(Path.Combine(parent, "exoinsights")).FullName;
        File.WriteAllText(Path.Combine(legacy, "state.json"), "{}");

        var folder = InsightsOptions.StateDirIn(parent);

        folder.ShouldBe(Path.Combine(parent, "exoinvestigate"));
        File.Exists(Path.Combine(folder, "state.json")).ShouldBeTrue();
        Directory.Exists(legacy).ShouldBeFalse();
    }

    [Fact]
    public void LeaveTheOldFolder_WhenTheNewOneExists()
    {
        Directory.CreateDirectory(Path.Combine(parent, "exoinsights"));
        Directory.CreateDirectory(Path.Combine(parent, "exoinvestigate"));

        InsightsOptions.StateDirIn(parent);

        Directory.Exists(Path.Combine(parent, "exoinsights")).ShouldBeTrue();
    }
}
