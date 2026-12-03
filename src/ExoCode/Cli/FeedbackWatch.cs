using System.Net;
using System.Net.Http.Json;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.Web;

namespace ExoCode.Cli;

/// <summary>
/// <c>exocode watch</c>: waits until feedback for a review is waiting, says so in one line and ends. It never
/// takes the feedback, so <c>wait_for_feedback</c> stays the one place it is delivered.
/// </summary>
/// <param name="createHandler">Sends the requests; the tests pass an in-memory server.</param>
public sealed class FeedbackWatch(GitReader git, Func<HttpMessageHandler>? createHandler = null)
{
    public const int Found = 0;
    public const int NotRunning = 2;
    public const int NoReview = 3;

    public const string NotRunningMessage = "ExoCode is not running.";
    public const string NoReviewMessage = "No ExoCode review is open for this repo.";

    public static readonly TimeSpan PollWait = TimeSpan.FromSeconds(60);

    public async Task<int> RunAsync(
        string repoPath, string? reviewId, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        var sessionPath = await FindSessionFileAsync(repoPath, reviewId, cancellationToken);
        if (sessionPath is null || SessionFile.Read(sessionPath) is not { } session)
        {
            await error.WriteLineAsync(NoReviewMessage);
            return NoReview;
        }

        if (!session.ProcessRunning())
        {
            await error.WriteLineAsync(NotRunningMessage);
            return NotRunning;
        }

        using var http = new HttpClient(createHandler?.Invoke() ?? new SocketsHttpHandler(), disposeHandler: true)
        {
            BaseAddress = new Uri($"http://127.0.0.1:{session.Port}/"),
            Timeout = PollWait + TimeSpan.FromSeconds(30),
        };
        http.DefaultRequestHeaders.Add(ServerSession.HeaderName, session.Token);

        var waitSec = (int)PollWait.TotalSeconds;
        while (true)
        {
            PendingFeedback? pending;
            try
            {
                using var response = await http.GetAsync(
                    $"api/reviews/{session.ReviewId}/feedback/pending?waitSec={waitSec}", cancellationToken);
                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict)
                {
                    await error.WriteLineAsync(NoReviewMessage);
                    return NoReview;
                }

                if (!response.IsSuccessStatusCode)
                {
                    await error.WriteLineAsync(NotRunningMessage);
                    return NotRunning;
                }

                pending = await response.Content.ReadFromJsonAsync<PendingFeedback>(cancellationToken);
            }
            catch (Exception exception) when (
                exception is HttpRequestException or IOException or ObjectDisposedException or System.Text.Json.JsonException
                || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                await error.WriteLineAsync(NotRunningMessage);
                return NotRunning;
            }

            var id = session.ReviewId;
            switch (pending?.Status)
            {
                case "feedback":
                    var count = pending.CommentCount ?? 0;
                    await output.WriteLineAsync(
                        $"ExoCode: {count} {(count == 1 ? "comment" : "comments")} waiting in review {id}. Call wait_for_feedback with reviewId {id}.");
                    return Found;
                case "finished":
                    await output.WriteLineAsync($"ExoCode: the developer finished review {id}. Call wait_for_feedback with reviewId {id}.");
                    return Found;
            }
        }
    }

    /// <summary>The command that watches <paramref name="reviewId"/> in the repo at <paramref name="repoRoot"/>.</summary>
    public static string CommandFor(string repoRoot, string reviewId) =>
        CommandFor(LauncherFor(Environment.ProcessPath, typeof(FeedbackWatch).Assembly.Location), repoRoot, reviewId);

    public static string CommandFor(string launcher, string repoRoot, string reviewId) =>
        $"{launcher} watch --repo \"{repoRoot.Replace('\\', '/')}\" --review {reviewId}";

    /// <summary>
    /// How a shell starts this same build of the tool: <c>exocode</c> when it runs from its own executable, as when
    /// installed, and <c>dotnet "path/ExoCode.dll"</c> when <c>dotnet</c> runs it, as <c>dnx</c> does.
    /// </summary>
    public static string LauncherFor(string? processPath, string assemblyPath) =>
        processPath is not null && Path.GetFileNameWithoutExtension(processPath.Replace('\\', '/')).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? $"dotnet \"{assemblyPath.Replace('\\', '/')}\""
            : "exocode";

    private async Task<string?> FindSessionFileAsync(string repoPath, string? reviewId, CancellationToken cancellationToken)
    {
        RepoLocation location;
        try
        {
            location = await git.LocateAsync(repoPath, cancellationToken);
        }
        catch (ExoCodeException)
        {
            return null;
        }

        if (reviewId is not null)
        {
            return SessionFile.FindByReview(location.GitDir, reviewId);
        }

        var branch = await git.CurrentBranchAsync(location.Root, cancellationToken);
        return branch is null ? null : SessionFile.PathFor(location.GitDir, branch);
    }
}
