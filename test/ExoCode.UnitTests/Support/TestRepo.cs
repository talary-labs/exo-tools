using System.Diagnostics;
using System.Text;

namespace ExoCode.UnitTests.Support;

/// <summary>A throwaway repo driven through the real git binary.</summary>
public sealed class TestRepo(string root)
{
    public string Root { get; } = root;

    public static TestRepo Init(string path, string initialBranch = "main")
    {
        Directory.CreateDirectory(path);
        RunGit(path, "init", "--quiet", "-b", initialBranch);
        var repo = new TestRepo(path);
        repo.Configure();
        return repo;
    }

    public static string InitBare(string path, string initialBranch = "main")
    {
        Directory.CreateDirectory(path);
        RunGit(path, "init", "--quiet", "--bare", "-b", initialBranch);
        return path;
    }

    public static TestRepo Clone(string source, string path)
    {
        RunGit(Path.GetDirectoryName(path)!, "clone", "--quiet", "--config", "core.autocrlf=false", source, path);
        var repo = new TestRepo(path);
        repo.Configure();
        return repo;
    }

    public string Git(params string[] arguments) => RunGit(Root, arguments);

    public TestRepo Write(string path, string content) => WriteBytes(path, Encoding.UTF8.GetBytes(content));

    public TestRepo WriteBytes(string path, byte[] content)
    {
        var fullPath = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllBytes(fullPath, content);
        return this;
    }

    public TestRepo Delete(string path)
    {
        File.Delete(Path.Combine(Root, path));
        return this;
    }

    /// <summary>Stages everything and commits; returns the new commit.</summary>
    public string Commit(string message = "change")
    {
        Git("add", "-A");
        Git("commit", "--quiet", "--allow-empty", "-m", message);
        return Git("rev-parse", "HEAD");
    }

    public string Head(string reference = "HEAD") => Git("rev-parse", reference);

    /// <summary>Writes commits straight into the object store with <c>git fast-import</c>, leaving the working tree alone.</summary>
    public void FastImport(string stream) => RunGitWithInput(Root, stream, "fast-import", "--quiet");

    public static string RunGit(string workingDirectory, params string[] arguments) =>
        RunGitWithInput(workingDirectory, null, arguments);

    private static string RunGitWithInput(string workingDirectory, string? standardInput, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = standardInput is not null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
        };
        startInfo.Environment["GIT_TERMINAL_PROMPT"] = "0";
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        if (standardInput is not null)
        {
            using var input = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false)) { NewLine = "\n" };
            input.Write(standardInput);
        }

        var errorTask = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        var error = errorTask.GetAwaiter().GetResult();

        return process.ExitCode == 0
            ? output.Trim()
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
    }

    private void Configure()
    {
        Git("config", "user.name", "ExoCode Tests");
        Git("config", "user.email", "tests@exocode.local");
        Git("config", "commit.gpgsign", "false");
        Git("config", "core.autocrlf", "false");
    }
}
