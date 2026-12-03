using ExoCode.AzureDevOps;

namespace ExoCode.UnitTests.AzureDevOps;

/// <summary>Recorded az output from pull requests 111709 and 110096 of Contoso.Cargo.Inspection, emails replaced.</summary>
internal static class Fixtures
{
    public static readonly AzureDevOpsRepository Inspection =
        new("contoso", "Contoso Engineering", "Contoso.Cargo.Inspection");

    public static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AzureDevOps", "Fixtures", name));
}
