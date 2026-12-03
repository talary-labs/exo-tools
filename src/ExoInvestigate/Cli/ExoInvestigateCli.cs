using System.CommandLine;
using System.CommandLine.Invocation;
using System.Reflection;
using ExoInvestigate.Investigations;
using ExoInvestigate.Mcp;
using ExoInvestigate.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExoInvestigate.Cli;

public static class ExoInvestigateCli
{
    public static RootCommand Create()
    {
        var root = new RootCommand(
            "ExoInvestigate: investigate an issue with evidence, findings and a live report. "
            + "With no arguments it serves the investigation tools to an AI agent over MCP on stdin and stdout.")
        {
            CreateOpenCommand(),
            WatchCommand.Create("ExoInvestigate", () => Path.Combine(new InsightsOptions().StateDir, "claim.json")),
        };

        root.SetAction((_, cancellationToken) => McpServerMode.RunAsync(cancellationToken));
        root.Options.OfType<VersionOption>().Single().Action = new PrintVersionAction();
        return root;
    }

    /// <summary>The tool's package version, such as <c>0.1.0</c>.</summary>
    public static string Version =>
        typeof(ExoInvestigateCli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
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

    /// <summary><c>exoinvestigate open</c>: opens the page by hand on the investigations saved on this machine, until stopped.</summary>
    private static Command CreateOpenCommand()
    {
        var noBrowser = new Option<bool>("--no-browser") { Description = "Print the address without opening a browser." };
        var open = new Command("open", "Open the ExoInvestigate page on the investigations saved on this machine and keep serving it until Ctrl+C.") { noBrowser };
        open.SetAction(async (parseResult, cancellationToken) =>
        {
            using var host = ExoInvestigateServices.BuildHost();
            await host.StartAsync(cancellationToken);
            var server = host.Services.GetRequiredService<InsightsServer>();
            var session = host.Services.GetRequiredService<InsightsSession>();
            await server.EnsureStartedAsync(cancellationToken);
            session.Claim(server.Port, server.Token, takeOver: false);
            var latest = session.Investigations.OrderByDescending(i => i.CreatedAt).FirstOrDefault();
            var url = server.PageUrl(latest?.Id);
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
