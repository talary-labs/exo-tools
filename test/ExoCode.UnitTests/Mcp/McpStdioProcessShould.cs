using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ExoCode.Mcp;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Mcp;

public sealed class McpStdioProcessShould : IDisposable
{
    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task WriteOnlyProtocolMessagesToStdout_AndStop_WhenStdinCloses()
    {
        var repo = RepoWithFeatureBranch(temp);
        repo.Write("src/a.cs", "class A { int x; }\n").Commit();
        using var process = StartExoCode();
        var stderr = process.StandardError.ReadToEndAsync(Ct);

        await SendAsync(process, new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "test", version = "1" } },
        });
        var initialized = await ReadLineAsync(process);
        await SendAsync(process, new { jsonrpc = "2.0", method = "notifications/initialized" });
        await SendAsync(process, new { jsonrpc = "2.0", id = 2, method = "tools/list" });
        var tools = await ReadLineAsync(process);
        await SendAsync(process, new
        {
            jsonrpc = "2.0",
            id = 3,
            method = "tools/call",
            @params = new { name = "open_review", arguments = new { repoPath = repo.Root } },
        });
        var opened = await ReadLineAsync(process);

        process.StandardInput.Close();
        var rest = await process.StandardOutput.ReadToEndAsync(Ct);
        await process.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);

        foreach (var line in (string[])[initialized, tools, opened, .. rest.Split('\n', StringSplitOptions.RemoveEmptyEntries)])
        {
            JsonNode.Parse(line)!["jsonrpc"]!.GetValue<string>().ShouldBe("2.0", line);
        }

        JsonNode.Parse(tools)!["result"]!["tools"]!.AsArray().Count.ShouldBe(8);
        var result = JsonNode.Parse(opened)!["result"]!;
        result["isError"]?.GetValue<bool>().ShouldBeFalse();
        result["structuredContent"]!["browserOpened"]!.GetValue<bool>().ShouldBeFalse();
        result["structuredContent"]!["url"]!.GetValue<string>().ShouldStartWith("http://127.0.0.1:");
        (await stderr).ShouldContain("Opened review");
    }

    private static Process StartExoCode()
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(typeof(ReviewTools).Assembly.Location);
        startInfo.Environment[ReviewTools.NoBrowserVariable] = "1";
        return Process.Start(startInfo)!;
    }

    private static async Task SendAsync(Process process, object message)
    {
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(message));
        await process.StandardInput.FlushAsync(Ct);
    }

    private static async Task<string> ReadLineAsync(Process process)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        return await process.StandardOutput.ReadLineAsync(timeout.Token) ?? throw new EndOfStreamException("stdout closed");
    }
}
