using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class PullRequestRefreshShould
{
    [Fact]
    public async Task FetchThePullRequestAgain_OnceItsCommentsAreOlderThanTheInterval()
    {
        using var fixture = await FixtureAsync(TimeSpan.Zero);
        using var page = PageOpen(fixture);
        var lookups = fixture.Reader.Lookups;

        await fixture.Comments.Registry.RefreshAsync(Ct);
        await fixture.Sync.Start(fixture.Review).Completed.WaitAsync(Ct);

        fixture.Reader.Lookups.ShouldBeGreaterThan(lookups);
    }

    [Fact]
    public async Task LeaveThePullRequestAlone_WhileNoPageShowsTheReview()
    {
        using var fixture = await FixtureAsync(TimeSpan.Zero);
        var lookups = fixture.Reader.Lookups;

        await fixture.Comments.Registry.RefreshAsync(Ct);

        fixture.Reader.Lookups.ShouldBe(lookups);
    }

    [Fact]
    public async Task LeaveThePullRequestAlone_WhileItsCommentsAreFresh()
    {
        using var fixture = await FixtureAsync(TimeSpan.FromHours(1));
        using var page = PageOpen(fixture);
        var lookups = fixture.Reader.Lookups;

        await fixture.Comments.Registry.RefreshAsync(Ct);

        fixture.Reader.Lookups.ShouldBe(lookups);
    }

    private static IDisposable PageOpen(AzureDevOpsFixture fixture) =>
        fixture.Comments.Services.GetRequiredService<ReviewEvents>().Subscribe(fixture.Review.Id);

    private static async Task<AzureDevOpsFixture> FixtureAsync(TimeSpan interval)
    {
        var fixture = await AzureDevOpsFixture.CreateAsync(services => services.AddSingleton(
            new ReviewRegistryOptions(WatchWorkingTree: false, PullRequestRefreshInterval: interval)));
        await fixture.FetchAsync();
        return fixture;
    }
}
