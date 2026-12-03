using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

[Trait("Category", "Performance")]
public sealed class LargeReviewPerformanceShould : IAsyncLifetime
{
    private static readonly TimeSpan ReviewBudget = TimeSpan.FromMilliseconds(500);

    private LargeReview large = null!;

    public async ValueTask InitializeAsync()
    {
        large = await LargeReview.CreateAsync();
        LargeReview.Report($"Open review of {LargeReview.FileCount} changed files", large.OpenTime);
    }

    public async ValueTask DisposeAsync() => await large.DisposeAsync();

    [Fact]
    public async Task AnswerTheReviewInUnder500Ms_WhenTheBranchChanges2000Files()
    {
        var median = await LargeReview.MedianAsync(async () =>
        {
            using var response = await large.Client.GetAsync(large.Base, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            await response.Content.ReadAsByteArrayAsync(Ct);
        });

        LargeReview.Report("GET review", median);
        var files = JsonDocument.Parse(await large.Client.GetStringAsync(large.Base, Ct)).RootElement.GetProperty("files");
        files.GetArrayLength().ShouldBe(LargeReview.FileCount);
        median.ShouldBeLessThan(ReviewBudget);
    }

    [Fact]
    public async Task AnswerTheReviewAndThreadsInUnder500Ms_WhenManyFilesHaveThreads()
    {
        await AddThreadsAsync(every: 10);

        var review = await LargeReview.MedianAsync(async () => (await large.Client.GetAsync(large.Base, Ct)).EnsureSuccessStatusCode());
        var threads = await LargeReview.MedianAsync(async () =>
            (await large.Client.GetAsync($"{large.Base}/threads", Ct)).EnsureSuccessStatusCode());

        LargeReview.Report("GET review with 200 threads", review);
        LargeReview.Report("GET threads with 200 threads", threads);
        review.ShouldBeLessThan(ReviewBudget);
        threads.ShouldBeLessThan(ReviewBudget);
    }

    [Fact]
    public async Task CheckAnUnmovedHeadWithoutRebuildingTheReview()
    {
        var registry = large.Services.GetRequiredService<ReviewRegistry>();
        var builder = large.Services.GetRequiredService<ReviewBuilder>();
        var snapshot = large.Review.Snapshot;

        var poll = await LargeReview.MedianAsync(async () => (await registry.RefreshAsync(large.Review, Ct)).ShouldBeFalse());
        var rebuild = await LargeReview.MedianAsync(() => builder.RebuildAsync(large.Review.Target, snapshot, ReviewMode.Committed, Ct));

        LargeReview.Report("Head poll, head not moved", poll);
        LargeReview.Report("Rebuild of the snapshot", rebuild);
        large.Review.Snapshot.ShouldBeSameAs(snapshot);
        poll.ShouldBeLessThan(rebuild / 3);
    }

    [Fact]
    public async Task ReanchorOnlyTheThreadsOfChangedFiles_WhenACommitTouchesOneFile()
    {
        await AddThreadsAsync(every: 10);
        var registry = large.Services.GetRequiredService<ReviewRegistry>();
        large.Repo.Write(LargeReview.PathOf(0), "// rewritten\n" + string.Concat(
            Enumerable.Range(1, LargeReview.LinesPerFile - 1).Select(line => $"// file 0 line {line}\n")));
        large.Repo.Commit("touch one file");

        var stopwatch = Stopwatch.StartNew();
        (await registry.RefreshAsync(large.Review, Ct)).ShouldBeTrue();
        var elapsed = stopwatch.Elapsed;

        LargeReview.Report("Refresh after a one-file commit, 200 threads", elapsed);
        using (await large.Review.LockAsync(Ct))
        {
            large.Review.State.Threads.Count(thread => thread.Outdated).ShouldBe(0);
            large.Review.State.Threads.Single(thread => thread.File == LargeReview.PathOf(0)).Position!.StartLine.ShouldBe(3);
        }

        elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }

    private async Task AddThreadsAsync(int every)
    {
        for (var index = 0; index < LargeReview.FileCount; index += every)
        {
            var response = await large.Client.PostAsJsonAsync(
                $"{large.Base}/threads",
                new { file = LargeReview.PathOf(index), side = "head", startLine = 2, endLine = 3, body = "Look here." },
                Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
        }
    }
}
