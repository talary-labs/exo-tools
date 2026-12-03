using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Support;

/// <summary>A review of a feature branch with a 60 line file, for comment and thread tests.</summary>
public sealed class CommentFixture : IDisposable
{
    private CommentFixture(TempFolder temp, ServiceProvider services, TestRepo repo, OpenReview review)
    {
        Temp = temp;
        Services = services;
        Repo = repo;
        Review = review;
    }

    public TempFolder Temp { get; }

    public ServiceProvider Services { get; }

    public TestRepo Repo { get; }

    public OpenReview Review { get; }

    public ReviewRegistry Registry => Services.GetRequiredService<ReviewRegistry>();

    public ReviewComments Comments => Services.GetRequiredService<ReviewComments>();

    public static string Lines(int count, Func<int, string>? line = null) =>
        string.Concat(Enumerable.Range(1, count).Select(number => (line?.Invoke(number) ?? $"line {number}") + "\n"));

    /// <summary>
    /// <c>src/a.cs</c> has 60 lines on <c>main</c> and line 1 changed on <c>feature</c>; <c>src/b.cs</c> is unchanged.
    /// </summary>
    public static async Task<CommentFixture> CreateAsync(Action<IServiceCollection>? configure = null)
    {
        var temp = new TempFolder();
        var repo = TestRepo.Init(temp.Combine("repo"));
        repo.Write("src/a.cs", Lines(60)).Write("src/b.cs", Lines(10)).Commit("initial");
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("src/a.cs", Lines(60, number => number == 1 ? "changed 1" : $"line {number}")).Commit("feature");

        var services = Services(configure: configure);
        var registry = services.GetRequiredService<ReviewRegistry>();
        var opened = await registry.OpenAsync(repo.Root, null, null, Ct);
        return new CommentFixture(temp, services, repo, registry.Find(opened.Id)!);
    }

    public Task<ThreadView> ThreadAsync(int startLine, int endLine, string body = "Use a guard clause.", string side = "head", string file = "src/a.cs") =>
        Comments.CreateThreadAsync(Review, new NewThread(file, side, startLine, endLine, body), Ct);

    public async Task<ReviewState> StateAsync()
    {
        using (await Review.LockAsync(Ct))
        {
            return Review.State;
        }
    }

    public async Task<ReviewThread?> FindThreadAsync(string threadId) =>
        (await StateAsync()).Threads.FirstOrDefault(thread => thread.Id == threadId);

    public void Dispose()
    {
        Services.Dispose();
        Temp.Dispose();
    }
}
