using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExoCode.Mcp;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Cli;

/// <summary>The live companion loop end to end, with <c>exocode open</c> and <c>exocode watch</c> as real processes.</summary>
[Collection(TimingCollection.Name)]
public sealed class LiveCompanionProcessShould : IDisposable
{
    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task ShowASaveWithin3Seconds_AndEndTheWatcher_WhenCommentsOnUncommittedCodeAreSent()
    {
        // Arrange
        var repo = RepoWithFeatureBranch(temp);
        using var open = Start("open", "--repo", repo.Root, "--mode", "workingTree", "--no-browser");
        _ = open.StandardError.ReadToEndAsync(Ct);
        var url = new Uri(await ReadLineAsync(open));
        var reviewId = url.AbsolutePath.Split('/')[^1];
        var token = url.Query["?token=".Length..];
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{url.Port}/api/reviews/{reviewId}/") };
        http.DefaultRequestHeaders.Add(ServerSession.HeaderName, token);

        try
        {
            // Act: save an edit and wait for the review to show it.
            repo.Write("src/a.cs", "class A { int saved; }\n");
            var saved = Stopwatch.StartNew();
            JsonElement? file = null;
            while (file is null && saved.Elapsed < TimeSpan.FromSeconds(10))
            {
                var review = JsonDocument.Parse(await http.GetStringAsync("", Ct)).RootElement;
                file = review.GetProperty("files").EnumerateArray()
                    .Where(entry => entry.GetProperty("path").GetString() == "src/a.cs")
                    .Select(entry => (JsonElement?)entry)
                    .FirstOrDefault();
                await Task.Delay(100, Ct);
            }

            var shownAfter = saved.Elapsed;
            var created = await http.PostAsJsonAsync(
                "threads", new { file = "src/a.cs", side = "head", startLine = 1, endLine = 1, body = "Name the field." }, Ct);

            using var watch = Start("watch", "--repo", repo.Root);
            var watchOutput = watch.StandardOutput.ReadToEndAsync(Ct);
            await Task.Delay(1000, Ct);
            (await http.PostAsync("send", null, Ct)).EnsureSuccessStatusCode();
            var sent = Stopwatch.StartNew();
            await watch.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);
            var watchEndedAfter = sent.Elapsed;
            var pending = JsonDocument.Parse(await http.GetStringAsync("feedback/pending?waitSec=1", Ct)).RootElement;

            // Assert
            file.ShouldNotBeNull().GetProperty("uncommitted").GetBoolean().ShouldBeTrue();
            shownAfter.ShouldBeLessThan(TimeSpan.FromSeconds(3));
            created.StatusCode.ShouldBe(System.Net.HttpStatusCode.Created);
            watch.ExitCode.ShouldBe(0);
            (await watchOutput).ShouldBe(
                $"ExoCode: 1 comment waiting in review {reviewId}. Call wait_for_feedback with reviewId {reviewId}.{Environment.NewLine}");
            watchEndedAfter.ShouldBeLessThan(TimeSpan.FromSeconds(2));
            pending.GetProperty("status").GetString().ShouldBe("feedback");
            pending.GetProperty("commentCount").GetInt32().ShouldBe(1);
        }
        finally
        {
            open.Kill(entireProcessTree: true);
            await open.WaitForExitAsync(Ct);
        }

        // A killed server leaves its session file behind; the watcher sees that nothing answers.
        using var stale = Start("watch", "--repo", repo.Root);
        var staleError = stale.StandardError.ReadToEndAsync(Ct);
        await stale.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);
        stale.ExitCode.ShouldBe(2);
        (await staleError).Trim().ShouldBe("ExoCode is not running.");
    }

    private static Process Start(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(typeof(ReviewTools).Assembly.Location);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return Process.Start(startInfo)!;
    }

    private static async Task<string> ReadLineAsync(Process process)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        return await process.StandardOutput.ReadLineAsync(timeout.Token) ?? throw new EndOfStreamException("stdout closed");
    }
}
