using System.ComponentModel;
using System.Text;
using CliWrap;

namespace Exo.Platform.Processes;

/// <summary>The outcome of a program that ran to the end.</summary>
public sealed record ProcessOutcome(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Runs external programs, such as the checks of a tool's doctor command.</summary>
public interface IProcessRunner
{
    /// <summary>
    /// Runs the program and returns its outcome whatever the exit code, or null when it cannot be started.
    /// Throws <see cref="TimeoutException"/> when it runs past <paramref name="timeout"/>.
    /// </summary>
    Task<ProcessOutcome?> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}

public sealed class ProcessRunner : IProcessRunner
{
    /// <inheritdoc/>
    public async Task<ProcessOutcome?> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var standardOutput = new StringBuilder();
        var standardError = new StringBuilder();
        var command = CliWrap.Cli.Wrap(fileName)
            .WithArguments(arguments)
            .WithWorkingDirectory(workingDirectory)
            .WithEnvironmentVariables(environment => environment
                .Set("GIT_TERMINAL_PROMPT", "0")
                .Set("GCM_INTERACTIVE", "never")
                .Set("AZURE_CORE_NO_COLOR", "1")
                .Set("AZURE_CORE_COLLECT_TELEMETRY", "false")
                .Set("AZURE_EXTENSION_USE_DYNAMIC_INSTALL", "no"))
            .WithValidation(CommandResultValidation.None)
            .WithStandardOutputPipe(PipeTarget.ToStringBuilder(standardOutput, Encoding.UTF8))
            .WithStandardErrorPipe(PipeTarget.ToStringBuilder(standardError, Encoding.UTF8));

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            var result = await command.ExecuteAsync(deadline.Token);
            return new ProcessOutcome(result.ExitCode, standardOutput.ToString(), standardError.ToString().Trim());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{Path.GetFileName(fileName)} did not finish within {timeout.TotalSeconds:0} seconds.");
        }
        catch (Win32Exception)
        {
            return null;
        }
    }
}
