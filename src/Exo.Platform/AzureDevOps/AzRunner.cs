using System.ComponentModel;
using System.Text;
using CliWrap;

namespace Exo.Platform.AzureDevOps;

/// <summary>The outcome of one az call that ran to the end.</summary>
public sealed record AzResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Runs read-only Azure CLI commands.</summary>
public interface IAzRunner
{
    /// <summary>
    /// Runs az with JSON output and returns its result whatever the exit code. Throws
    /// <see cref="AzureDevOpsException"/> when az is missing, times out or the command is not read-only.
    /// </summary>
    Task<AzResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken);
}

/// <summary>Runs the Azure CLI through CliWrap, capturing both streams so nothing reaches our stdout.</summary>
public sealed class AzRunner(Func<AzExecutable?> resolveExecutable) : IAzRunner
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly Lazy<AzExecutable?> executable = new(resolveExecutable);

    public AzRunner()
        : this(AzExecutableResolver.ResolveForThisMachine)
    {
    }

    /// <summary>The executable in use, null when az was not found.</summary>
    public AzExecutable? Executable => executable.Value;

    /// <inheritdoc/>
    public async Task<AzResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        AzCommandGuard.EnsureReadOnly(arguments);

        var resolved = executable.Value ?? throw AzMissing();
        var standardOutput = new StringBuilder();
        var standardError = new StringBuilder();

        var command = CliWrap.Cli.Wrap(resolved.FileName)
            .WithArguments([.. resolved.LeadingArguments, .. arguments, "--output", "json", "--only-show-errors"])
            .WithEnvironmentVariables(environment => environment
                .Set("AZURE_CORE_NO_COLOR", "1")
                .Set("AZURE_CORE_COLLECT_TELEMETRY", "false")
                .Set("AZURE_CORE_SURVEY_MESSAGE", "false")
                .Set("AZURE_EXTENSION_USE_DYNAMIC_INSTALL", "no"))
            .WithValidation(CommandResultValidation.None)
            .WithStandardOutputPipe(PipeTarget.ToStringBuilder(standardOutput, Encoding.UTF8))
            .WithStandardErrorPipe(PipeTarget.ToStringBuilder(standardError, Encoding.UTF8));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            var result = await command.ExecuteAsync(timeout.Token);
            return new AzResult(result.ExitCode, standardOutput.ToString(), standardError.ToString().Trim());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AzureDevOpsException(
                AzureDevOpsState.Error,
                $"Azure DevOps did not answer within {Timeout.TotalSeconds:0} seconds.");
        }
        catch (Win32Exception)
        {
            throw AzMissing();
        }
    }

    private static AzureDevOpsException AzMissing() =>
        new(AzureDevOpsState.AzMissing, "Install the Azure CLI to read from Azure DevOps.");
}

/// <summary>Keeps every az call to the one read command Exo tools need.</summary>
public static class AzCommandGuard
{
    /// <summary>Throws unless the arguments are <c>account get-access-token</c>, which only reads the developer's login.</summary>
    public static void EnsureReadOnly(IReadOnlyList<string> arguments)
    {
        if (IsReadOnly(arguments))
        {
            return;
        }

        throw new AzureDevOpsException(
            AzureDevOpsState.Error,
            $"Exo tools only read from Azure DevOps and refused to run az {string.Join(' ', arguments.Take(3))}.");
    }

    public static bool IsReadOnly(IReadOnlyList<string> arguments) => arguments is ["account", "get-access-token", ..];
}

/// <summary>Turns a failed az call into the state it leaves the Azure DevOps reads in.</summary>
public static class AzFailureClassifier
{
    public static AzureDevOpsException Classify(AzResult result)
    {
        var text = $"{result.StandardError}\n{result.StandardOutput}";

        if (Contains(text, "az extension add")
            || Contains(text, "is misspelled or not recognized by the system")
            || Contains(text, "requires the extension azure-devops"))
        {
            return new AzureDevOpsException(
                AzureDevOpsState.ExtensionMissing,
                "Run az extension add --name azure-devops to read from Azure DevOps.");
        }

        if (Contains(text, "az login")
            || Contains(text, "az devops login")
            || Contains(text, "TF400813")
            || System.Text.RegularExpressions.Regex.IsMatch(text, @"(?<![\w])401(?![\w])"))
        {
            return new AzureDevOpsException(AzureDevOpsState.NotLoggedIn, "Run az login to read from Azure DevOps.");
        }

        return new AzureDevOpsException(AzureDevOpsState.Error, FirstErrorLine(result));
    }

    private static bool Contains(string text, string value) => text.Contains(value, StringComparison.OrdinalIgnoreCase);

    private static string FirstErrorLine(AzResult result)
    {
        var line = result.StandardError
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        if (line is null)
        {
            return $"az exited with code {result.ExitCode}.";
        }

        return line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase) ? line["ERROR:".Length..].Trim() : line;
    }
}
