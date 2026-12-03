using ExoCode.AzureDevOps;
using ExoCode.Cli;

namespace ExoCode.UnitTests.Cli;

public sealed class DoctorShould
{
    private const string Repo = "/Users/dev/src/app";
    private const string AzVersionJson = """{"azure-cli": "2.67.0", "extensions": {"azure-devops": "1.0.1"}}""";
    private const string AccountJson = """{"user": {"name": "dev@example.com", "type": "user"}}""";
    private const string PluginSettings = """{"enabledPlugins": {"pr-reviewer@claude-code-templates": true, "exo@exo": true}}""";

    private readonly FakeProcessRunner runner = new();
    private readonly Dictionary<string, string> environment = [];
    private readonly Dictionary<string, string> files = [];
    private AzExecutable? az = new("/usr/local/bin/az", [], Utf8: true);

    public DoctorShould()
    {
        runner.Answer("git --version", "git version 2.47.1\n");
        runner.Answer("git rev-parse --show-toplevel", $"{Repo}\n");
        runner.Answer("git symbolic-ref --quiet --short refs/remotes/origin/HEAD", "origin/main\n");
        runner.Answer("git remote get-url origin", "https://contoso@dev.azure.com/contoso/Contoso%20Engineering/_git/app\n");
        runner.Answer("az version --output json", AzVersionJson);
        runner.Answer("az account show --output json", AccountJson);
        files["/Users/dev/.claude.json"] = """{"mcpServers": {"exocode": {"command": "exocode"}}}""";
    }

    [Fact]
    public async Task PassEveryCheck_WhenEverythingIsPresent()
    {
        // Act
        var (report, text) = await RunAsync();

        // Assert
        report.Checks.ShouldAllBe(check => check.Status == DoctorStatus.Ok);
        report.ExitCode.ShouldBe(0);
        text.ShouldContain("[ok]   git                     2.47.1");
        text.ShouldContain("Azure CLI               2.67.0 (UTF-8 runner)");
        text.ShouldNotContain("azure-devops extension");
        text.ShouldContain("logged in as dev@example.com");
        text.ShouldContain("main (from origin/HEAD)");
        text.ShouldContain("Reviews: work");
        text.ShouldContain("Agent loop: works");
        text.ShouldContain("Pull request comments: work");
    }

    [Fact]
    public async Task ShowTheAzureDevOpsRepo_WhenRunInsideARepoOnAzureDevOps()
    {
        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain($"[ok]   Repo                    {Repo}");
        text.ShouldContain("contoso / Contoso Engineering / app");
    }

    [Fact]
    public async Task FailTheLoginWithRunAzLogin_WhenTheAzureCliIsNotLoggedIn()
    {
        // Arrange
        runner.Answer("az account show --output json", "", exitCode: 1, standardError: "Please run 'az login' to setup account.");

        // Act
        var (report, text) = await RunAsync();

        // Assert
        report.Checks.Single(check => check.Name == "Azure CLI login").Status.ShouldBe(DoctorStatus.Fail);
        text.ShouldContain("fix: Run az login.");
        text.ShouldContain("Reviews: work");
        text.ShouldContain("Agent loop: works");
        text.ShouldContain("Pull request comments: do not work (Run az login.)");
        report.ExitCode.ShouldBe(0);
    }

    [Fact]
    public async Task PassTheLogin_WhenNotLoggedInButAPersonalAccessTokenIsSet()
    {
        // Arrange
        runner.Answer("az account show --output json", "", exitCode: 1);
        environment["AZURE_DEVOPS_EXT_PAT"] = "token";

        // Act
        var (report, _) = await RunAsync();

        // Assert
        report.Checks.Single(check => check.Name == "Azure CLI login").Status.ShouldBe(DoctorStatus.Ok);
    }

    [Fact]
    public async Task SayPullRequestCommentsWork_WithoutTheAzureDevOpsExtension()
    {
        // Arrange
        runner.Answer("az version --output json", """{"azure-cli": "2.67.0", "extensions": {}}""");

        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain("Pull request comments: work");
    }

    [Fact]
    public async Task ExitZeroAndSayPullRequestCommentsDoNotWork_WhenTheAzureCliIsMissing()
    {
        // Arrange
        az = null;

        // Act
        var (report, text) = await RunAsync();

        // Assert
        report.ExitCode.ShouldBe(0);
        text.ShouldContain("[fail] Azure CLI");
        text.ShouldContain(Doctor.InstallAz);
        text.ShouldContain("Reviews: work");
        text.ShouldContain("Pull request comments: do not work");
        runner.Calls.ShouldNotContain(call => call.StartsWith("az ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FailAndExitNonZero_WhenGitIsNotOnThePath()
    {
        // Arrange
        runner.NotFound("git");

        // Act
        var (report, text) = await RunAsync();

        // Assert
        report.ExitCode.ShouldBe(1);
        text.ShouldContain("[fail] git                     not found");
        text.ShouldContain(Doctor.InstallGit);
        text.ShouldContain("Reviews: do not work (install git)");
        text.ShouldContain("Agent loop: does not work (install git)");
        text.ShouldContain("Pull request comments: do not work (install git)");
    }

    [Fact]
    public async Task Warn_WhenGitIsOlderThanTwoThirty()
    {
        // Arrange
        runner.Answer("git --version", "git version 2.25.1\n");

        // Act
        var (report, text) = await RunAsync();

        // Assert
        text.ShouldContain("[warn] git                     2.25.1 is older than 2.30");
        report.ExitCode.ShouldBe(0);
    }

    [Fact]
    public async Task Warn_WhenACommandTimesOut()
    {
        // Arrange
        runner.TimeOut("az account show --output json");

        // Act
        var (report, _) = await RunAsync();

        // Assert
        report.Checks.Single(check => check.Name == "Azure CLI login").Status.ShouldBe(DoctorStatus.Warn);
    }

    [Fact]
    public async Task SaySo_WhenTheFolderIsNotARepo()
    {
        // Arrange
        runner.Answer("git rev-parse --show-toplevel", "", exitCode: 128);

        // Act
        var (report, text) = await RunAsync();

        // Assert
        text.ShouldContain("[--]   Repo                    the current folder is not in a git repo");
        report.Checks.ShouldNotContain(check => check.Name == "Default branch");
        report.ExitCode.ShouldBe(0);
    }

    [Fact]
    public async Task FallBackToTheLocalMain_WhenOriginHeadIsNotSet()
    {
        // Arrange
        runner.Answer("git symbolic-ref --quiet --short refs/remotes/origin/HEAD", "", exitCode: 1);
        runner.Answer("git rev-parse --verify --quiet refs/heads/main", "abc\n");

        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain("main (origin/HEAD is not set)");
    }

    [Fact]
    public async Task HintAtThePlugin_WhenExoCodeIsNotSetUp()
    {
        // Arrange
        files.Clear();

        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain("[warn] Claude Code connection");
        text.ShouldContain("/plugin install exo@exo");
    }

    [Fact]
    public async Task PassTheConnection_WhenThePluginIsEnabled()
    {
        // Arrange
        files.Clear();
        files["/Users/dev/.claude/settings.json"] = PluginSettings;

        // Act
        var (report, text) = await RunAsync();

        // Assert
        report.Checks.ShouldAllBe(check => check.Status == DoctorStatus.Ok);
        text.ShouldContain("the exo plugin starts it");
    }

    [Theory]
    [InlineData(".claude/settings.json")]
    [InlineData(".claude/settings.local.json")]
    public async Task PassTheConnection_WhenTheRepoEnablesThePlugin(string settingsFile)
    {
        // Arrange
        files.Clear();
        files[$"{Repo}/{settingsFile}"] = PluginSettings;

        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain("the exo plugin starts it");
    }

    [Fact]
    public async Task NotCountADisabledPlugin()
    {
        // Arrange
        files.Clear();
        files["/Users/dev/.claude/settings.json"] = """{"enabledPlugins": {"exo@exo": false}}""";

        // Act
        var (report, _) = await RunAsync();

        // Assert
        report.Checks.Single(check => check.Name == "Claude Code connection").Status.ShouldBe(DoctorStatus.Warn);
    }

    [Fact]
    public async Task WarnThatExoCodeStartsTwice_WhenThePluginIsEnabledAndItIsAlsoRegistered()
    {
        // Arrange
        files["/Users/dev/.claude/settings.json"] = PluginSettings;

        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain("[warn] Claude Code connection  exocode starts twice");
        text.ShouldContain("claude mcp remove --scope user exocode");
    }

    [Fact]
    public async Task WarnAboutAnOldSkillCopy_WhenThePluginIsEnabled()
    {
        // Arrange
        files.Clear();
        files["/Users/dev/.claude/settings.json"] = PluginSettings;
        files["/Users/dev/.claude/skills/exocode-review/SKILL.md"] = "---\nname: exocode-review\n---\n";

        // Act
        var (_, text) = await RunAsync();

        // Assert
        text.ShouldContain("[warn] Claude Code skill");
        text.ShouldContain("Delete the folder ~/.claude/skills/exocode-review.");
    }

    [Fact]
    public async Task CountTheProjectMcpFile_AsARegistration()
    {
        // Arrange
        files.Clear();
        files[$"{Repo}/.mcp.json"] = """{"mcpServers": {"exocode": {}}}""";

        // Act
        var (report, _) = await RunAsync();

        // Assert
        report.Checks.Single(check => check.Name == "Claude Code connection").Status.ShouldBe(DoctorStatus.Ok);
    }

    [Fact]
    public async Task RunOnlyReadOnlyCommands()
    {
        // Act
        await RunAsync();

        // Assert
        runner.Calls.ShouldBe(
        [
            "git --version",
            "az version --output json",
            "az account show --output json",
            "git rev-parse --show-toplevel",
            "git symbolic-ref --quiet --short refs/remotes/origin/HEAD",
            "git remote get-url origin",
        ]);
    }

    [Theory]
    [InlineData("git version 2.47.1.windows.2", "2.47.1")]
    [InlineData("git version 2.39.5 (Apple Git-154)", "2.39.5")]
    [InlineData("git version 2.30.0\n", "2.30.0")]
    [InlineData("not git", null)]
    public void ParseTheGitVersion(string output, string? expected) =>
        Doctor.ParseGitVersion(output)?.ToString().ShouldBe(expected);

    private async Task<(DoctorReport Report, string Text)> RunAsync()
    {
        var machine = new DoctorMachine(
            new Version(10, 0, 1),
            "git",
            az,
            Repo,
            "/Users/dev",
            "open",
            name => environment.GetValueOrDefault(name),
            path => files.GetValueOrDefault(path.Replace('\\', '/')));

        var report = await new Doctor(runner, machine).RunAsync(TestContext.Current.CancellationToken);
        using var writer = new StringWriter { NewLine = "\n" };
        report.WriteTo(writer);
        return (report, writer.ToString());
    }

    /// <summary>Answers commands by their text (the program's file name and arguments); anything else exits with 1.</summary>
    private sealed class FakeProcessRunner : IProcessRunner
    {
        private readonly Dictionary<string, ProcessOutcome> answers = [];
        private readonly HashSet<string> missing = [];
        private readonly HashSet<string> timeouts = [];

        public List<string> Calls { get; } = [];

        public void Answer(string command, string standardOutput, int exitCode = 0, string standardError = "") =>
            answers[command] = new ProcessOutcome(exitCode, standardOutput, standardError);

        public void NotFound(string program) => missing.Add(program);

        public void TimeOut(string command) => timeouts.Add(command);

        public Task<ProcessOutcome?> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            var program = Path.GetFileName(fileName);
            if (missing.Contains(program))
            {
                return Task.FromResult<ProcessOutcome?>(null);
            }

            var command = $"{program} {string.Join(' ', arguments)}";
            Calls.Add(command);
            if (timeouts.Contains(command))
            {
                throw new TimeoutException(command);
            }

            return Task.FromResult<ProcessOutcome?>(answers.GetValueOrDefault(command) ?? new ProcessOutcome(1, "", ""));
        }
    }
}
