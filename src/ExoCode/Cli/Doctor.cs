using System.Text.Json;
using ExoCode.AzureDevOps;

namespace ExoCode.Cli;

public enum DoctorStatus
{
    Ok,
    Warn,
    Fail,
    Info,
}

/// <param name="Fix">What the developer should run or install, when the check did not pass.</param>
public sealed record DoctorCheck(DoctorStatus Status, string Name, string Detail, string? Fix = null);

/// <summary>What <see cref="Doctor"/> needs to know about the machine it checks.</summary>
/// <param name="BrowserLauncher">The program that opens the browser, or null when there is none.</param>
/// <param name="ReadFile">The text of a file, or null when it does not exist.</param>
public sealed record DoctorMachine(
    Version DotnetVersion,
    string Git,
    AzExecutable? Az,
    string WorkingDirectory,
    string HomeFolder,
    string? BrowserLauncher,
    Func<string, string?> GetEnvironmentVariable,
    Func<string, string?> ReadFile)
{
    public static DoctorMachine ForThisMachine() => new(
        Environment.Version,
        ExecutableSearch.ForThisMachine("git"),
        AzExecutableResolver.ResolveForThisMachine(),
        Environment.CurrentDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        FindBrowserLauncher(),
        Environment.GetEnvironmentVariable,
        path => File.Exists(path) ? File.ReadAllText(path) : null);

    private static string? FindBrowserLauncher()
    {
        if (OperatingSystem.IsWindows())
        {
            return "Windows shell";
        }

        var launcher = Exo.Platform.Processes.BrowserLauncher.LauncherForThisMachine();
        return Path.IsPathRooted(launcher) && File.Exists(launcher) ? Path.GetFileName(launcher) : null;
    }
}

/// <summary>The outcome of <c>exocode doctor</c>: one line per check and which features work.</summary>
public sealed record DoctorReport(IReadOnlyList<DoctorCheck> Checks, bool GitWorks, string? PullRequestCommentsFix)
{
    public int ExitCode => GitWorks ? 0 : 1;

    public void WriteTo(TextWriter output)
    {
        const int nameWidth = 24;
        foreach (var check in Checks)
        {
            var status = check.Status switch
            {
                DoctorStatus.Ok => "[ok]",
                DoctorStatus.Warn => "[warn]",
                DoctorStatus.Fail => "[fail]",
                _ => "[--]",
            };
            output.WriteLine($"{status,-7}{check.Name,-nameWidth}{check.Detail}");
            if (check.Fix is not null)
            {
                output.WriteLine($"{"",-7}{"",-nameWidth}fix: {check.Fix}");
            }
        }

        var gitFix = GitWorks ? null : "install git";
        output.WriteLine();
        output.WriteLine($"Reviews: {(GitWorks ? "work" : $"do not work ({gitFix})")}");
        output.WriteLine($"Agent loop: {(GitWorks ? "works" : $"does not work ({gitFix})")}");
        var pullRequestFix = gitFix ?? PullRequestCommentsFix;
        output.WriteLine($"Pull request comments: {(pullRequestFix is null ? "work" : $"do not work ({pullRequestFix})")}");
    }
}

/// <summary>Checks git, the Azure CLI and its login, the current repo and the Claude Code connection, reading only.</summary>
public sealed class Doctor(IProcessRunner runner, DoctorMachine machine)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public static readonly Version MinimumGit = new(2, 30);

    public const string InstallGit = "Install git from https://git-scm.com.";

    public const string InstallAz = "Install the Azure CLI from https://aka.ms/installazurecli.";


    public const string Login = "Run az login.";

    public const string InstallPlugin = "In Claude Code, run /plugin install exo@exo.";

    public const string RemoveOwnRegistration = "Run claude mcp remove --scope user exocode.";

    public const string DeleteOldSkill = "Delete the folder ~/.claude/skills/exocode-review.";

    public async Task<DoctorReport> RunAsync(CancellationToken cancellationToken)
    {
        List<DoctorCheck> checks = [new(DoctorStatus.Ok, ".NET runtime", machine.DotnetVersion.ToString())];

        var git = await CheckGitAsync(cancellationToken);
        checks.Add(git);
        var gitWorks = git.Status != DoctorStatus.Fail;

        var azChecks = await CheckAzureCliAsync(cancellationToken);
        checks.AddRange(azChecks);
        var pullRequestFix = azChecks.FirstOrDefault(check => check.Status != DoctorStatus.Ok)?.Fix;

        string? repoRoot = null;
        if (gitWorks)
        {
            var (repoChecks, root) = await CheckRepoAsync(cancellationToken);
            checks.AddRange(repoChecks);
            repoRoot = root;
        }

        checks.Add(machine.BrowserLauncher is null
            ? new DoctorCheck(DoctorStatus.Warn, "Browser launcher", "not found", "Install xdg-utils, or open the printed review address by hand.")
            : new DoctorCheck(DoctorStatus.Ok, "Browser launcher", machine.BrowserLauncher));

        var pluginEnabled = PluginEnabled(repoRoot);
        checks.Add(CheckClaudeConnection(repoRoot, pluginEnabled));
        if (pluginEnabled && machine.ReadFile(Path.Join(machine.HomeFolder, ".claude", "skills", "exocode-review", "SKILL.md")) is not null)
        {
            checks.Add(new DoctorCheck(
                DoctorStatus.Warn, "Claude Code skill", "an old copy in ~/.claude/skills loads next to the plugin's skill", DeleteOldSkill));
        }

        return new DoctorReport(checks, gitWorks, pullRequestFix);
    }

    private async Task<DoctorCheck> CheckGitAsync(CancellationToken cancellationToken)
    {
        const string name = "git";
        var result = await TryRunAsync(machine.Git, ["--version"], cancellationToken);
        if (result.TimedOut)
        {
            return new DoctorCheck(DoctorStatus.Warn, name, "did not answer within 15 seconds");
        }

        if (result.Outcome is not { Succeeded: true } outcome)
        {
            return new DoctorCheck(DoctorStatus.Fail, name, "not found", InstallGit);
        }

        var version = ParseGitVersion(outcome.StandardOutput);
        if (version is null)
        {
            return new DoctorCheck(DoctorStatus.Warn, name, $"unknown version: {outcome.StandardOutput.Trim()}");
        }

        return version < MinimumGit
            ? new DoctorCheck(DoctorStatus.Warn, name, $"{version} is older than {MinimumGit}", "Update git from https://git-scm.com.")
            : new DoctorCheck(DoctorStatus.Ok, name, version.ToString());
    }

    /// <summary>The version in <c>git --version</c> output such as <c>git version 2.47.1.windows.2</c>.</summary>
    public static Version? ParseGitVersion(string output)
    {
        var words = output.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words is not ["git", "version", var text, ..])
        {
            return null;
        }

        var numbers = text.Split('.').TakeWhile(part => part.All(char.IsAsciiDigit) && part.Length > 0).Take(3).ToList();
        return numbers.Count >= 2 ? Version.Parse(string.Join('.', numbers)) : null;
    }

    private async Task<List<DoctorCheck>> CheckAzureCliAsync(CancellationToken cancellationToken)
    {
        const string cli = "Azure CLI";
        const string login = "Azure CLI login";

        if (machine.Az is not { } az)
        {
            return
            [
                new(DoctorStatus.Fail, cli, "not found (optional, for pull request comments)", InstallAz),
                new(DoctorStatus.Info, login, "skipped, needs the Azure CLI"),
            ];
        }

        var version = await TryRunAsync(az.FileName, [.. az.LeadingArguments, "version", "--output", "json"], cancellationToken);
        if (version.TimedOut)
        {
            return
            [
                new(DoctorStatus.Warn, cli, "did not answer within 15 seconds", "Run az version to see what it waits for."),
            ];
        }

        if (version.Outcome is not { Succeeded: true } outcome)
        {
            return [new(DoctorStatus.Fail, cli, $"found at {az.FileName} but did not run", InstallAz)];
        }

        var cliVersion = ParseAzVersion(outcome.StandardOutput);
        var runner = az.Utf8 ? "UTF-8 runner" : "az.cmd, non-ASCII text may be garbled";
        List<DoctorCheck> checks = [new(DoctorStatus.Ok, cli, $"{cliVersion ?? "unknown version"} ({runner})")];
        checks.Add(await CheckLoginAsync(az, cancellationToken));
        return checks;
    }

    private async Task<DoctorCheck> CheckLoginAsync(AzExecutable az, CancellationToken cancellationToken)
    {
        const string name = "Azure CLI login";
        var account = await TryRunAsync(az.FileName, [.. az.LeadingArguments, "account", "show", "--output", "json"], cancellationToken);
        if (account.Outcome is { Succeeded: true } outcome)
        {
            return new DoctorCheck(DoctorStatus.Ok, name, $"logged in as {ParseAccountUser(outcome.StandardOutput) ?? "an unknown user"}");
        }

        if (!string.IsNullOrEmpty(machine.GetEnvironmentVariable("AZURE_DEVOPS_EXT_PAT")))
        {
            return new DoctorCheck(DoctorStatus.Ok, name, "AZURE_DEVOPS_EXT_PAT is set");
        }

        return account.TimedOut
            ? new DoctorCheck(DoctorStatus.Warn, name, "did not answer within 15 seconds", Login)
            : new DoctorCheck(DoctorStatus.Fail, name, "not logged in", Login);
    }

    /// <summary>The <c>azure-cli</c> version from <c>az version</c>.</summary>
    public static string? ParseAzVersion(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.TryGetProperty("azure-cli", out var cliElement) ? cliElement.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ParseAccountUser(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("user", out var user)
                && user.TryGetProperty("name", out var name)
                    ? name.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<(List<DoctorCheck> Checks, string? Root)> CheckRepoAsync(CancellationToken cancellationToken)
    {
        var top = await TryRunAsync(machine.Git, ["rev-parse", "--show-toplevel"], cancellationToken);
        if (top.Outcome is not { Succeeded: true } topOutcome)
        {
            return ([new(DoctorStatus.Info, "Repo", "the current folder is not in a git repo")], null);
        }

        var root = topOutcome.StandardOutput.Trim();
        List<DoctorCheck> checks = [new(DoctorStatus.Ok, "Repo", root)];
        checks.Add(await CheckDefaultBranchAsync(root, cancellationToken));

        var remote = await TryRunAsync(machine.Git, ["remote", "get-url", "origin"], cancellationToken, root);
        var repository = remote.Outcome is { Succeeded: true } remoteOutcome
            ? AzureDevOpsRemote.Parse(remoteOutcome.StandardOutput.Trim())
            : null;
        checks.Add(repository is null
            ? new DoctorCheck(DoctorStatus.Info, "Azure DevOps repo", "origin is not on Azure DevOps, so there are no pull request comments")
            : new DoctorCheck(
                DoctorStatus.Ok,
                "Azure DevOps repo",
                $"{repository.Organization} / {repository.Project} / {repository.Repository}"));
        return (checks, root);
    }

    private async Task<DoctorCheck> CheckDefaultBranchAsync(string root, CancellationToken cancellationToken)
    {
        const string name = "Default branch";
        var originHead = await TryRunAsync(
            machine.Git, ["symbolic-ref", "--quiet", "--short", "refs/remotes/origin/HEAD"], cancellationToken, root);
        if (originHead.Outcome is { Succeeded: true } outcome)
        {
            var reference = outcome.StandardOutput.Trim();
            var branch = reference.StartsWith("origin/", StringComparison.Ordinal) ? reference["origin/".Length..] : reference;
            return new DoctorCheck(DoctorStatus.Ok, name, $"{branch} (from origin/HEAD)");
        }

        foreach (var candidate in new[] { "main", "master" })
        {
            var exists = await TryRunAsync(
                machine.Git, ["rev-parse", "--verify", "--quiet", $"refs/heads/{candidate}"], cancellationToken, root);
            if (exists.Outcome is { Succeeded: true })
            {
                return new DoctorCheck(DoctorStatus.Ok, name, $"{candidate} (origin/HEAD is not set)");
            }
        }

        return new DoctorCheck(
            DoctorStatus.Warn,
            name,
            "not found: origin/HEAD is not set and there is no main or master",
            "Run git remote set-head origin --auto, or pass --base to exocode open.");
    }

    private DoctorCheck CheckClaudeConnection(string? repoRoot, bool pluginEnabled)
    {
        const string name = "Claude Code connection";
        string?[] configs =
        [
            machine.ReadFile(Path.Join(machine.HomeFolder, ".claude.json")),
            repoRoot is null ? null : machine.ReadFile(Path.Join(repoRoot, ".mcp.json")),
        ];
        var registered = configs.Any(text => text?.Contains("\"exocode\"", StringComparison.Ordinal) == true);

        return (pluginEnabled, registered) switch
        {
            (true, true) => new DoctorCheck(
                DoctorStatus.Warn, name, "exocode starts twice: from the plugin and from your own MCP registration", RemoveOwnRegistration),
            (true, false) => new DoctorCheck(DoctorStatus.Ok, name, "the exo plugin starts it"),
            (false, true) => new DoctorCheck(DoctorStatus.Ok, name, "exocode is registered as an MCP server"),
            (false, false) => new DoctorCheck(DoctorStatus.Warn, name, "exocode is not set up in Claude Code", InstallPlugin),
        };
    }

    /// <summary>Whether the user's or the repo's Claude Code settings turn on the exo plugin from any marketplace.</summary>
    private bool PluginEnabled(string? repoRoot)
    {
        string?[] settingsFiles =
        [
            Path.Join(machine.HomeFolder, ".claude", "settings.json"),
            repoRoot is null ? null : Path.Join(repoRoot, ".claude", "settings.json"),
            repoRoot is null ? null : Path.Join(repoRoot, ".claude", "settings.local.json"),
        ];

        return settingsFiles.Any(path => path is not null && EnablesPlugin(machine.ReadFile(path)));
    }

    private static bool EnablesPlugin(string? text)
    {
        if (text is null)
        {
            return false;
        }

        try
        {
            using var settings = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return settings.RootElement.ValueKind == JsonValueKind.Object
                && settings.RootElement.TryGetProperty("enabledPlugins", out var plugins)
                && plugins.ValueKind == JsonValueKind.Object
                && plugins.EnumerateObject().Any(plugin =>
                    plugin.Name.StartsWith("exo@", StringComparison.Ordinal) && plugin.Value.ValueKind == JsonValueKind.True);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<(ProcessOutcome? Outcome, bool TimedOut)> TryRunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        string? workingDirectory = null)
    {
        try
        {
            var outcome = await runner.RunAsync(
                fileName, arguments, workingDirectory ?? machine.WorkingDirectory, Timeout, cancellationToken);
            return (outcome, false);
        }
        catch (TimeoutException)
        {
            return (null, true);
        }
    }
}

