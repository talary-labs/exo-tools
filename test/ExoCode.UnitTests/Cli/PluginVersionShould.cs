using System.Reflection;
using System.Text.Json;
using ExoCode.Cli;

namespace ExoCode.UnitTests.Cli;

/// <summary>The plugin, its marketplace entry and the tools carry the repo's version; the plugin starts the installed tools.</summary>
public sealed class PluginVersionShould
{
    private static readonly string RepoRoot = FindRepoRoot();

    private static readonly string PluginVersion =
        ReadJson("plugins/exo/.claude-plugin/plugin.json").GetProperty("version").GetString()!;

    [Fact]
    public void BeTheVersionInTheMarketplace()
    {
        var entry = ReadJson(".claude-plugin/marketplace.json").GetProperty("plugins").EnumerateArray()
            .Single(plugin => plugin.GetProperty("name").GetString() == "exo");

        entry.GetProperty("version").GetString().ShouldBe(PluginVersion);
    }

    [Fact]
    public void HaveTheMajorAndMinorVersionOfTheRepo()
    {
        var repoVersion = ReadJson("version.json").GetProperty("version").GetString()!;

        PluginVersion.ShouldStartWith($"{repoVersion}.");
    }

    [Theory]
    [InlineData("exocode")]
    [InlineData("exorelease")]
    [InlineData("exoinvestigate")]
    public void StartEachToolAsItsInstalledCommand(string tool)
    {
        var server = ReadJson("plugins/exo/.mcp.json").GetProperty("mcpServers").GetProperty(tool);

        server.GetProperty("command").GetString().ShouldBe(tool);
    }

    [Fact]
    public void GiveTheToolTheMajorAndMinorVersionOfTheRepo()
    {
        var version = typeof(AgentSkill).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var repoVersion = ReadJson("version.json").GetProperty("version").GetString()!;

        version.ShouldStartWith($"{repoVersion}.");
    }

    private static JsonElement ReadJson(string relativePath) =>
        JsonDocument.Parse(File.ReadAllText(Path.Join(RepoRoot, relativePath))).RootElement;

    private static string FindRepoRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Join(folder.FullName, ".claude-plugin", "marketplace.json")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException(".claude-plugin/marketplace.json was not found above the test output folder.");
    }
}
