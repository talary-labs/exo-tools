using System.ComponentModel;
using System.Text;
using CliWrap;

namespace Exo.Platform.Git;

/// <summary>The outcome of one git call.</summary>
public sealed record GitResult(int ExitCode, byte[] StandardOutputBytes, string StandardError)
{
    public bool Succeeded => ExitCode == 0;

    public string StandardOutput => Encoding.UTF8.GetString(StandardOutputBytes);
}

/// <summary>A git call that exited with an error, or git that could not be started.</summary>
public sealed class GitCommandException(string message) : ExoException(message);

/// <summary>Runs the git binary without ever prompting for input.</summary>
public sealed class GitRunner
{
    private static readonly Lazy<string> Executable = new(() => ExecutableSearch.ForThisMachine("git"));

    /// <summary>Runs git and returns its result whatever the exit code.</summary>
    public async Task<GitResult> TryRunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        string? standardInput = null)
    {
        using var standardOutput = new MemoryStream();
        var standardError = new StringBuilder();

        var command = CliWrap.Cli.Wrap(Executable.Value)
            .WithArguments(["-c", "core.quotepath=off", .. arguments])
            .WithWorkingDirectory(workingDirectory)
            .WithEnvironmentVariables(environment => environment
                .Set("GIT_TERMINAL_PROMPT", "0")
                .Set("GCM_INTERACTIVE", "never")
                .Set("GIT_OPTIONAL_LOCKS", "0"))
            .WithValidation(CommandResultValidation.None)
            .WithStandardOutputPipe(PipeTarget.ToStream(standardOutput))
            .WithStandardErrorPipe(PipeTarget.ToStringBuilder(standardError, Encoding.UTF8));

        if (standardInput is not null)
        {
            command = command.WithStandardInputPipe(PipeSource.FromString(standardInput, Encoding.UTF8));
        }

        try
        {
            var result = await command.ExecuteAsync(cancellationToken);
            return new GitResult(result.ExitCode, standardOutput.ToArray(), standardError.ToString().Trim());
        }
        catch (Win32Exception exception)
        {
            throw new GitCommandException($"Could not run git: {exception.Message}. Is git installed and on the PATH?");
        }
    }

    /// <summary>Runs git and returns its output as text, throwing when git exits with an error.</summary>
    public async Task<string> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        string? standardInput = null) =>
        EnsureSucceeded(await TryRunAsync(workingDirectory, arguments, cancellationToken, standardInput), arguments)
            .StandardOutput;

    /// <summary>Runs git and returns its raw output, throwing when git exits with an error.</summary>
    public async Task<byte[]> RunForBytesAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken) =>
        EnsureSucceeded(await TryRunAsync(workingDirectory, arguments, cancellationToken), arguments)
            .StandardOutputBytes;

    private static GitResult EnsureSucceeded(GitResult result, IReadOnlyList<string> arguments) =>
        result.Succeeded
            ? result
            : throw new GitCommandException(
                $"git {string.Join(' ', arguments)} failed with exit code {result.ExitCode}: {result.StandardError}");
}
