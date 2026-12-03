using System.CommandLine;
using System.CommandLine.Invocation;
using System.Reflection;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ExoCode.Git;
using ExoCode.Mcp;
using ExoCode.Reviews;

namespace ExoCode.Cli;

public static class ExoCodeCli
{
    public static RootCommand Create() => Create(() => new Doctor(new ProcessRunner(), DoctorMachine.ForThisMachine()));

    /// <summary>The command line, with <paramref name="createDoctor"/> building the machine check.</summary>
    public static RootCommand Create(Func<Doctor> createDoctor)
    {
        var root = new RootCommand(
            "ExoCode: review a branch's changes against the default branch in the browser. "
            + "With no arguments it serves the review tools to an AI agent over MCP on stdin and stdout.")
        {
            CreateOpenCommand(),
            CreateWatchCommand(),
            CreateSkillCommand(),
            CreateDoctorCommand(createDoctor),
        };

        root.SetAction((_, cancellationToken) => McpServerMode.RunAsync(cancellationToken));
        root.Options.OfType<VersionOption>().Single().Action = new PrintVersionAction();
        return root;
    }

    /// <summary>The tool's package version, such as <c>0.1.0</c>.</summary>
    public static string Version =>
        typeof(ExoCodeCli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    // The built-in action prints the entry assembly's version, which is not this tool when it runs in a test host.
    private sealed class PrintVersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            parseResult.InvocationConfiguration.Output.WriteLine(Version);
            return 0;
        }
    }

    private static Command CreateSkillCommand()
    {
        var install = new Option<string?>("--install")
        {
            Description = "Write SKILL.md into this folder instead of printing it. Without a folder: ~/.claude/skills/exocode-review.",
            Arity = ArgumentArity.ZeroOrOne,
        };

        var skill = new Command("skill", "Print the Claude Code skill that runs the ExoCode review loop.") { install };
        skill.SetAction(parseResult =>
        {
            var output = parseResult.InvocationConfiguration.Output;
            if (parseResult.GetResult(install) is not null)
            {
                var folder = parseResult.GetValue(install) is { Length: > 0 } given ? given : AgentSkill.DefaultInstallFolder();
                output.WriteLine($"Wrote {AgentSkill.Install(Path.GetFullPath(folder))}");
                return 0;
            }

            var bytes = AgentSkill.ReadBytes();
            if (ReferenceEquals(output, Console.Out))
            {
                // Raw bytes, so the console code page cannot change the text on its way to a redirected file.
                using var stdout = Console.OpenStandardOutput();
                stdout.Write(bytes);
            }
            else
            {
                output.Write(new UTF8Encoding(false).GetString(bytes));
            }

            return 0;
        });
        return skill;
    }

    private static Command CreateDoctorCommand(Func<Doctor> createDoctor)
    {
        var doctor = new Command("doctor", "Check git, the Azure CLI and its login, the current repo and the Claude Code connection.");
        doctor.SetAction(async (parseResult, cancellationToken) =>
        {
            var report = await createDoctor().RunAsync(cancellationToken);
            report.WriteTo(parseResult.InvocationConfiguration.Output);
            return report.ExitCode;
        });
        return doctor;
    }

    private static Command CreateOpenCommand()
    {
        var repo = new Option<string?>("--repo") { Description = "Folder inside the repo. Defaults to the current folder." };
        var branch = new Option<string?>("--branch") { Description = "Branch to review. Defaults to the checked-out branch." };
        var baseBranch = new Option<string?>("--base") { Description = "Branch to compare with. Defaults to the repo's default branch." };
        var noBrowser = new Option<bool>("--no-browser") { Description = "Print the review address without opening a browser." };
        var takeOver = new Option<bool>("--take-over") { Description = "Take over a review of the branch that another ExoCode session has open." };
        var mode = new Option<ReviewMode?>("--mode")
        {
            Description = "workingTree shows uncommitted edits, committed shows commits only. Defaults to workingTree; "
                + "a branch that is not checked out is always shown committed.",
        };

        var open = new Command("open", "Open a review of a local branch in the browser.") { repo, branch, baseBranch, noBrowser, mode, takeOver };
        open.SetAction((parseResult, cancellationToken) => OpenAsync(
            parseResult,
            parseResult.GetValue(repo) ?? Environment.CurrentDirectory,
            parseResult.GetValue(branch),
            parseResult.GetValue(baseBranch),
            parseResult.GetValue(mode),
            parseResult.GetValue(noBrowser),
            parseResult.GetValue(takeOver),
            cancellationToken));
        return open;
    }

    private static Command CreateWatchCommand()
    {
        var repo = new Option<string?>("--repo") { Description = "Folder inside the repo. Defaults to the current folder." };
        var review = new Option<string?>("--review") { Description = "Review id. Defaults to the review of the checked-out branch." };

        var watch = new Command(
            "watch",
            "Wait until the developer sends comments or finishes the review, print one line saying so and exit. "
            + "Exit codes: 0 feedback waiting, 2 ExoCode is not running, 3 no review is open.")
        {
            repo,
            review,
        };
        watch.SetAction((parseResult, cancellationToken) => new FeedbackWatch(new GitReader(new GitRunner())).RunAsync(
            parseResult.GetValue(repo) ?? Environment.CurrentDirectory,
            parseResult.GetValue(review),
            parseResult.InvocationConfiguration.Output,
            parseResult.InvocationConfiguration.Error,
            cancellationToken));
        return watch;
    }

    private static async Task<int> OpenAsync(
        ParseResult parseResult,
        string repo,
        string? branch,
        string? baseBranch,
        ReviewMode? mode,
        bool noBrowser,
        bool takeOver,
        CancellationToken cancellationToken)
    {
        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;

        var host = ExoCodeServices.BuildHost();
        try
        {
            await host.StartAsync(cancellationToken);
            var opened = await host.Services.GetRequiredService<ReviewRegistry>()
                .OpenAsync(repo, branch, baseBranch, mode, takeOver, cancellationToken);

            await output.WriteLineAsync(opened.Url.AbsoluteUri);
            await error.WriteLineAsync("Serving the review. Press Ctrl+C to stop.");
            if (!noBrowser)
            {
                host.Services.GetRequiredService<IBrowserLauncher>().Open(opened.Url);
            }

            var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.ApplicationStopping);
            await Task.Delay(Timeout.Infinite, stop.Token).ContinueWith(_ => { }, TaskScheduler.Default);
            return 0;
        }
        catch (BranchInUseException exception)
        {
            await error.WriteLineAsync($"{exception.Message} Run again with --take-over to take it over; the other session then stops saving.");
            return 1;
        }
        catch (ExoCodeException exception)
        {
            await error.WriteLineAsync(exception.Message);
            return 1;
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
            await ((IAsyncDisposable)host).DisposeAsync();
        }
    }
}
