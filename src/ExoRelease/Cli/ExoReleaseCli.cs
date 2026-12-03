using System.CommandLine;
using System.CommandLine.Invocation;
using System.Reflection;
using ExoRelease.Mcp;
using ExoRelease.Release;
using ExoRelease.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExoRelease.Cli;

public static class ExoReleaseCli
{
    public static RootCommand Create()
    {
        var root = new RootCommand(
            "ExoRelease: track a change, from its pull request's checks to Prod, until it is released. "
            + "With no arguments it serves the release tools to an AI agent over MCP on stdin and stdout.")
        {
            CreateOpenCommand(),
            WatchCommand.Create("ExoRelease", () => Path.Combine(new ReleaseOptions().StateDir, "claim.json")),
        };

        root.SetAction((_, cancellationToken) => McpServerMode.RunAsync(cancellationToken));
        root.Options.OfType<VersionOption>().Single().Action = new PrintVersionAction();
        return root;
    }

    /// <summary>The tool's package version, such as <c>0.1.0</c>.</summary>
    public static string Version =>
        typeof(ExoReleaseCli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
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

    /// <summary><c>exorelease open</c>: opens the page for the repo by hand and serves it until stopped.</summary>
    private static Command CreateOpenCommand()
    {
        var repo = new Option<string>("--repo") { Description = "A folder inside the repo. Default: the current folder." };
        var noBrowser = new Option<bool>("--no-browser") { Description = "Print the address without opening a browser." };
        var open = new Command("open", "Open the release page for a repo and keep serving it until Ctrl+C.") { repo, noBrowser };
        open.SetAction(async (parseResult, cancellationToken) =>
        {
            using var host = ExoReleaseServices.BuildHost();
            await host.StartAsync(cancellationToken);
            var server = host.Services.GetRequiredService<ReleaseServer>();
            var session = host.Services.GetRequiredService<ReleaseSession>();
            await server.EnsureStartedAsync(cancellationToken);
            session.Claim(server.Port, server.Token, takeOver: false);
            var opened = await session.OpenRepoAsync(parseResult.GetValue(repo) ?? Environment.CurrentDirectory, cancellationToken);
            var url = server.PageUrl(opened.Id);
            parseResult.InvocationConfiguration.Output.WriteLine(url);
            if (!parseResult.GetValue(noBrowser))
            {
                host.Services.GetRequiredService<IBrowserLauncher>().Open(url);
            }

            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }

            await host.StopAsync(CancellationToken.None);
            return 0;
        });
        return open;
    }
}
