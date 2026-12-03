using Exo.Platform.AzureDevOps;

namespace Exo.Platform.UnitTests.AzureDevOps;

/// <summary>Recorded az output and the repo it came from, Contoso.Cargo.Inspection.</summary>
internal static class Fixtures
{
    public static readonly AzureDevOpsRepository Inspection =
        new("contoso", "Contoso Engineering", "Contoso.Cargo.Inspection");

    public static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AzureDevOps", "Fixtures", name));
}
