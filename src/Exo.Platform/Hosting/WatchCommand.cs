using System.CommandLine;
using System.Net.Http.Json;
using Exo.Platform.Conversations;
using Exo.Platform.State;
using Exo.Platform.Web;

namespace Exo.Platform.Hosting;

/// <summary>
/// The <c>watch</c> command every Exo tool has: waits until something waits for the agent, says so in one line and ends.
/// It never takes the feedback, so <c>wait_for_feedback</c> stays the one place it is delivered.
/// </summary>
public static class WatchCommand
{
    public const int Found = 0;
    public const int NotRunning = 2;

    /// <param name="toolName">The tool's name as people read it, such as <c>ExoRelease</c>.</param>
    /// <param name="claimPath">The tool's claim file, which names the running process's port and token.</param>
    public static Command Create(string toolName, Func<string> claimPath)
    {
        var watch = new Command("watch", "Wait until feedback or news waits for the agent, print one line and exit.");
        watch.SetAction(async (parseResult, cancellationToken) =>
        {
            var output = parseResult.InvocationConfiguration.Output;
            var error = parseResult.InvocationConfiguration.Error;
            var claim = ToolClaim.Read(claimPath());
            if (claim is null || !claim.ProcessRunning())
            {
                await error.WriteLineAsync($"{toolName} is not running.");
                return NotRunning;
            }

            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{claim.Port}/"), Timeout = TimeSpan.FromSeconds(90) };
            http.DefaultRequestHeaders.Add(ServerSession.HeaderName, claim.Token);
            while (true)
            {
                PendingFeedback? pending;
                try
                {
                    pending = await http.GetFromJsonAsync<PendingFeedback>("api/feedback/pending?waitSec=60", cancellationToken);
                }
                catch (Exception exception) when (exception is HttpRequestException or IOException or System.Text.Json.JsonException
                                                      || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
                {
                    await error.WriteLineAsync($"{toolName} is not running.");
                    return NotRunning;
                }

                if (pending?.Status == "closed")
                {
                    await error.WriteLineAsync($"The {toolName} session is closed.");
                    return NotRunning;
                }

                if (pending?.Status == "finished")
                {
                    await output.WriteLineAsync($"{toolName}: the developer finished the session. Call wait_for_feedback.");
                    return Found;
                }

                if (pending?.Status == "feedback")
                {
                    await output.WriteLineAsync(
                        $"{toolName}: {pending.Count} {(pending.Count == 1 ? "item waits" : "items wait")} for you. Call wait_for_feedback.");
                    return Found;
                }
            }
        });
        return watch;
    }
}
