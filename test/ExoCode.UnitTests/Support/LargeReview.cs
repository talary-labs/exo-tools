using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Support;

/// <summary>An open review of a branch that changes <see cref="FileCount"/> files, served by a test web server.</summary>
public sealed class LargeReview : IAsyncDisposable
{
    public const int FileCount = 2000;

    public const int LinesPerFile = 20;

    private const int Port = 5173;

    private readonly ServerSession session = new ServerSession(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port, KeepAliveInterval = TimeSpan.FromSeconds(30) };
    private WebApplication app = null!;

    private LargeReview()
    {
    }

    public TempFolder Temp { get; } = new();

    public ServiceProvider Services { get; } = ReviewTestKit.Services(Port);

    public TestRepo Repo { get; private set; } = null!;

    public OpenReview Review { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    public TimeSpan OpenTime { get; private set; }

    public string Base => $"/api/reviews/{Review.Id}";

    public static string PathOf(int index) => $"src/folder{index % 50:D2}/File{index:D4}.cs";

    public static async Task<LargeReview> CreateAsync()
    {
        var review = new LargeReview();
        await review.InitializeAsync();
        return review;
    }

    /// <summary>Runs <paramref name="action"/> once to warm up, then <paramref name="runs"/> times, and returns the median.</summary>
    public static async Task<TimeSpan> MedianAsync(Func<Task> action, int runs = 5)
    {
        await action();
        List<TimeSpan> times = [];
        for (var run = 0; run < runs; run++)
        {
            var stopwatch = Stopwatch.StartNew();
            await action();
            times.Add(stopwatch.Elapsed);
        }

        return times.Order().ElementAt(runs / 2);
    }

    public static void Report(string measure, TimeSpan time) =>
        TestContext.Current.TestOutputHelper?.WriteLine($"{measure}: {time.TotalMilliseconds:F0} ms");

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (app is not null)
        {
            await app.DisposeAsync();
        }

        await Services.DisposeAsync();
        Temp.Dispose();
    }

    private async Task InitializeAsync()
    {
        Repo = TestRepo.Init(Temp.Combine("repo"));
        var stream = new StringBuilder();
        AppendCommit(stream, "main", "initial", changed: false);
        stream.Append("reset refs/heads/feature\nfrom refs/heads/main\n\n");
        AppendCommit(stream, "feature", "change every file", changed: true);
        Repo.FastImport(stream.ToString());
        Repo.Git("checkout", "--quiet", "feature");

        var registry = Services.GetRequiredService<ReviewRegistry>();
        var stopwatch = Stopwatch.StartNew();
        var opened = await registry.OpenAsync(Repo.Root, null, null, Ct);
        OpenTime = stopwatch.Elapsed;
        Review = registry.Find(opened.Id)!;

        var webRoot = Temp.Combine("wwwroot");
        Directory.CreateDirectory(webRoot);
        app = ReviewWebApp.Build(Services, session, builder => builder.WebHost.UseTestServer(), webRoot);
        await app.StartAsync(Ct);
        Client = app.GetTestClient();
        Client.BaseAddress = new Uri($"http://127.0.0.1:{Port}/");
        Client.DefaultRequestHeaders.Add(ServerSession.HeaderName, session.Token);
    }

    private static void AppendCommit(StringBuilder stream, string branch, string message, bool changed)
    {
        stream.Append($"commit refs/heads/{branch}\n")
            .Append("committer ExoCode Tests <tests@exocode.local> 1700000000 +0000\n")
            .Append($"data {message.Length}\n{message}\n");
        for (var index = 0; index < FileCount; index++)
        {
            var content = new StringBuilder();
            for (var line = 1; line <= LinesPerFile; line++)
            {
                content.Append(changed && line == LinesPerFile ? $"// changed {index}\n" : $"// file {index} line {line}\n");
            }

            stream.Append($"M 100644 inline {PathOf(index)}\ndata {content.Length}\n{content}\n");
        }

        stream.Append('\n');
    }
}
