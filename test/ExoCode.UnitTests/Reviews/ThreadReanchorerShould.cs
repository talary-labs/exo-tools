using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ThreadReanchorerShould : IAsyncLifetime
{
    private CommentFixture fixture = null!;

    private TestRepo Repo => fixture.Repo;

    public async ValueTask InitializeAsync() => fixture = await CommentFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task MoveTheThread_WhenLinesAreAddedAbove()
    {
        var thread = await fixture.ThreadAsync(40, 45);

        Repo.Write("src/a.cs", Content(60, insertAfter: 9, inserted: 3)).Commit();
        await fixture.Registry.RefreshAsync(Ct);

        var moved = (await fixture.FindThreadAsync(thread.Id))!;
        moved.Outdated.ShouldBeFalse();
        moved.Position.ShouldNotBeNull();
        (moved.Position.StartLine, moved.Position.EndLine).ShouldBe((43, 48));
        moved.Position.Commit.ShouldBe(fixture.Review.Snapshot.Head);
    }

    [Fact]
    public async Task OutdateTheThread_WhenACommentedLineChanges()
    {
        using var subscription = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(fixture.Review.Id);
        var thread = await fixture.ThreadAsync(40, 45);

        Repo.Write("src/a.cs", Content(60, change: 43)).Commit();
        await fixture.Registry.RefreshAsync(Ct);

        var outdated = (await fixture.FindThreadAsync(thread.Id))!;
        outdated.Outdated.ShouldBeTrue();
        outdated.OutdatedAt.ShouldNotBeNull();
        outdated.Position.ShouldBeNull();
        outdated.Anchor.Code.ShouldBe("line 40\nline 41\nline 42\nline 43\nline 44\nline 45");
        Events(subscription).OfType<ThreadsUpdated>().ShouldContain(new ThreadsUpdated(fixture.Review.Id, "reanchored"));
    }

    [Fact]
    public async Task FollowARename_WhenTheLinesAreUnchanged()
    {
        var thread = await fixture.ThreadAsync(12, 12);

        Repo.Git("mv", "src/a.cs", "src/renamed.cs");
        Repo.Commit();
        await fixture.Registry.RefreshAsync(Ct);

        var moved = (await fixture.FindThreadAsync(thread.Id))!;
        moved.Outdated.ShouldBeFalse();
        moved.File.ShouldBe("src/renamed.cs");
        moved.Position!.StartLine.ShouldBe(12);
    }

    [Fact]
    public async Task OutdateTheThread_WhenTheFileIsDeleted()
    {
        var thread = await fixture.ThreadAsync(12, 12);

        Repo.Delete("src/a.cs").Commit();
        await fixture.Registry.RefreshAsync(Ct);

        (await fixture.FindThreadAsync(thread.Id))!.Outdated.ShouldBeTrue();
    }

    [Fact]
    public async Task KeepAnOutdatedThreadOutdated_WhenTheLinesAreRestored()
    {
        var thread = await fixture.ThreadAsync(40, 45);
        var original = File.ReadAllText(Path.Combine(Repo.Root, "src/a.cs"));
        Repo.Write("src/a.cs", Content(60, change: 43)).Commit();
        await fixture.Registry.RefreshAsync(Ct);

        Repo.Write("src/a.cs", original).Commit();
        await fixture.Registry.RefreshAsync(Ct);

        (await fixture.FindThreadAsync(thread.Id))!.Outdated.ShouldBeTrue();
    }

    [Fact]
    public async Task MoveAThreadOnAnUnchangedFile()
    {
        var thread = await fixture.ThreadAsync(7, 7, file: "src/b.cs");

        Repo.Write("src/b.cs", "new first\n" + CommentFixture.Lines(10)).Commit();
        await fixture.Registry.RefreshAsync(Ct);

        (await fixture.FindThreadAsync(thread.Id))!.Position!.StartLine.ShouldBe(8);
    }

    [Fact]
    public async Task KeepTheThread_WhenAnotherFileChanges()
    {
        var thread = await fixture.ThreadAsync(40, 45);

        Repo.Write("src/c.cs", "new\n").Commit();
        await fixture.Registry.RefreshAsync(Ct);

        var kept = (await fixture.FindThreadAsync(thread.Id))!;
        kept.Position!.StartLine.ShouldBe(40);
        kept.Position.Commit.ShouldBe(fixture.Review.Snapshot.Head);
    }

    [Fact]
    public async Task MoveABaseSideThread_WhenTheBranchIsRebasedOntoANewMergeBase()
    {
        var thread = await fixture.ThreadAsync(40, 45, side: "base");
        Repo.Git("checkout", "--quiet", "main");
        Repo.Write("src/a.cs", Content(60, insertAfter: 10, inserted: 2, onMain: true)).Commit("main moves");
        Repo.Git("checkout", "--quiet", "feature");
        Repo.Git("rebase", "--quiet", "main");

        await fixture.Registry.RefreshAsync(Ct);

        var review = fixture.Review;
        review.Snapshot.MergeBase.ShouldBe(Repo.Head("main"));
        var moved = (await fixture.FindThreadAsync(thread.Id))!;
        moved.Outdated.ShouldBeFalse();
        moved.Position!.Commit.ShouldBe(review.Snapshot.MergeBase);
        (moved.Position.StartLine, moved.Position.EndLine).ShouldBe((42, 47));
    }

    [Fact]
    public async Task OutdateABaseSideThread_WhenTheNewMergeBaseChangesItsLines()
    {
        var thread = await fixture.ThreadAsync(40, 45, side: "base");
        Repo.Git("checkout", "--quiet", "main");
        Repo.Write("src/a.cs", Content(60, change: 44, onMain: true)).Commit("main moves");
        Repo.Git("checkout", "--quiet", "feature");
        Repo.Git("rebase", "--quiet", "main");

        await fixture.Registry.RefreshAsync(Ct);

        (await fixture.FindThreadAsync(thread.Id))!.Outdated.ShouldBeTrue();
    }

    // a.cs as on the branch (line 1 changed) or on main, with an optional insertion and changed line.
    private static string Content(int lineCount, int insertAfter = -1, int inserted = 0, int change = -1, bool onMain = false)
    {
        var lines = new List<string>();
        for (var number = 1; number <= lineCount; number++)
        {
            lines.Add(number == 1 && !onMain ? "changed 1" : number == change ? $"edited {number}" : $"line {number}");
            if (number == insertAfter)
            {
                lines.AddRange(Enumerable.Range(1, inserted).Select(index => $"inserted {index}"));
            }
        }

        return string.Concat(lines.Select(line => line + "\n"));
    }

    private static List<ReviewEvent> Events(ReviewEvents.Subscription subscription)
    {
        List<ReviewEvent> received = [];
        while (subscription.Reader.TryRead(out var update))
        {
            received.Add(update);
        }

        return received;
    }
}
