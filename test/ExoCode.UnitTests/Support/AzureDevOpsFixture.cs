using Microsoft.Extensions.DependencyInjection;
using ExoCode.AzureDevOps;
using ExoCode.Reviews;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Support;

/// <summary>A <see cref="CommentFixture"/> whose branch has an Azure DevOps pull request answered by a fake reader.</summary>
public sealed class AzureDevOpsFixture : IDisposable
{
    private AzureDevOpsFixture(CommentFixture comments, FakeAzureDevOpsReader reader)
    {
        Comments = comments;
        Reader = reader;
    }

    public CommentFixture Comments { get; }

    public FakeAzureDevOpsReader Reader { get; }

    public OpenReview Review => Comments.Review;

    public PullRequestSync Sync => Comments.Services.GetRequiredService<PullRequestSync>();

    public PullRequestSnapshot Current => Review.AzureDevOps.Current;

    public static async Task<AzureDevOpsFixture> CreateAsync(Action<IServiceCollection>? configure = null)
    {
        var reader = new FakeAzureDevOpsReader();
        var comments = await CommentFixture.CreateAsync(services =>
        {
            services.AddSingleton<IAzureDevOpsReader>(reader);
            configure?.Invoke(services);
        });
        return new AzureDevOpsFixture(comments, reader);
    }

    /// <summary>Waits for any fetch in progress, then fetches again with the reader's current answers.</summary>
    public async Task FetchAsync()
    {
        await Sync.Start(Review).Completed.WaitAsync(Ct);
        await Sync.Start(Review).Completed.WaitAsync(Ct);
    }

    /// <summary>Fetches <paramref name="threads"/> as the pull request's threads.</summary>
    public Task FetchAsync(params AzureDevOpsThread[] threads)
    {
        Reader.Threads = threads;
        return FetchAsync();
    }

    public async Task<IReadOnlyList<ThreadView>> ThreadsAsync() =>
        await Comments.Comments.ListAsync(Review, Ct);

    public async Task<ThreadView> ThreadAsync(string id) => (await ThreadsAsync()).Single(thread => thread.Id == id);

    public void Dispose() => Comments.Dispose();
}
