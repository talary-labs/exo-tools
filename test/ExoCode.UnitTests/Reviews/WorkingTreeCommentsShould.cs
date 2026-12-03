using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Mcp;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class WorkingTreeCommentsShould : IAsyncLifetime
{
    private CommentFixture fixture = null!;

    private TestRepo Repo => fixture.Repo;

    private OpenReview Review => fixture.Review;

    public async ValueTask InitializeAsync()
    {
        fixture = await CommentFixture.CreateAsync();

        // Line 2 is edited and saved but not committed, so the whole file is uncommitted content.
        Repo.Write("src/a.cs", Content(60, change: 2));
        await fixture.Registry.RefreshNowAsync(Review, Ct);
    }

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task StoreTheWorkingTreeBlob_WhenTheThreadIsOnUncommittedCode()
    {
        var file = Review.Snapshot.FindFile("src/a.cs")!;

        var created = await fixture.ThreadAsync(40, 40);

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        file.Uncommitted.ShouldBeTrue();
        thread.Position!.Blob.ShouldBe(file.HeadBlob);
        thread.Position.WorkingTree.ShouldBeTrue();
        thread.Position.Commit.ShouldBe(Review.Snapshot.Head);
        thread.Anchor.WorkingTree.ShouldBeTrue();
    }

    [Fact]
    public async Task NotMarkTheThreadAsWorkingTree_WhenItsFileHasNoUncommittedEdit()
    {
        var created = await fixture.ThreadAsync(5, 5, file: "src/b.cs");

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        thread.Position!.WorkingTree.ShouldBeFalse();
        thread.Anchor.WorkingTree.ShouldBeFalse();
    }

    [Fact]
    public async Task FollowItsLines_WhenLinesAreInsertedAboveAndSaved()
    {
        var created = await fixture.ThreadAsync(40, 40);

        Repo.Write("src/a.cs", "new 1\nnew 2\nnew 3\n" + Content(60, change: 2));
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        thread.Outdated.ShouldBeFalse();
        (thread.Position!.StartLine, thread.Position.EndLine).ShouldBe((43, 43));
        thread.Position.Blob.ShouldBe(Review.Snapshot.FindFile("src/a.cs")!.HeadBlob);
    }

    [Fact]
    public async Task MarkTheThreadOutdatedAndKeepItsCode_WhenItsLineChangesAndIsSaved()
    {
        var created = await fixture.ThreadAsync(40, 40);

        Repo.Write("src/a.cs", Content(60, change: 2, alsoChange: 40));
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        thread.Outdated.ShouldBeTrue();
        thread.Position.ShouldBeNull();
        thread.Anchor.Code.ShouldBe("line 40");
    }

    [Fact]
    public async Task StayOnItsLine_WhenTheUncommittedCodeIsCommittedUnchanged()
    {
        var created = await fixture.ThreadAsync(40, 40);

        var head = Repo.Commit("commit the edit");
        (await fixture.Registry.RefreshAsync(Review, Ct)).ShouldBeTrue();

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        thread.Outdated.ShouldBeFalse();
        (thread.Position!.StartLine, thread.Position.EndLine).ShouldBe((40, 40));
        thread.Position.Commit.ShouldBe(head);
        thread.Position.WorkingTree.ShouldBeFalse();
    }

    [Fact]
    public async Task FollowItsLines_WhenTheReviewSwitchesToCommittedCode()
    {
        var created = await fixture.ThreadAsync(40, 40);

        await fixture.Registry.SetModeAsync(Review, ReviewMode.Committed, Ct);

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        thread.Outdated.ShouldBeFalse();
        thread.Position!.StartLine.ShouldBe(40);
        thread.Position.WorkingTree.ShouldBeFalse();
    }

    [Fact]
    public async Task SayTheCommentWasWrittenOnTheWorkingTree_InTheFeedback()
    {
        await fixture.ThreadAsync(40, 40, body: "On uncommitted code.");
        await fixture.ThreadAsync(5, 5, body: "On committed code.", file: "src/b.cs");
        await fixture.Comments.SendAsync(Review, Ct);

        var result = await fixture.Services.GetRequiredService<FeedbackWaiter>().WaitAsync(Review, TimeSpan.FromSeconds(5), null, Ct);

        var onWorkingTree = result.Comments!.Single(comment => comment.Body == "On uncommitted code.");
        var onCommit = result.Comments!.Single(comment => comment.Body == "On committed code.");
        onWorkingTree.WorkingTree.ShouldBe(true);
        onWorkingTree.File.ShouldBe("src/a.cs");
        onWorkingTree.Lines.ShouldBe([40, 40]);
        onWorkingTree.Code.ShouldBe("line 40");
        onWorkingTree.Commit.ShouldBe(Review.Snapshot.Head);
        onCommit.WorkingTree.ShouldBeNull();

        var json = JsonSerializer.SerializeToElement(result, McpServerMode.JsonOptions).GetProperty("comments");
        json.EnumerateArray().Count(comment => comment.TryGetProperty("workingTree", out var flag) && flag.GetBoolean()).ShouldBe(1);
    }

    [Fact]
    public async Task SayTheReplyToAStepWasWrittenOnTheWorkingTree_InTheFeedback()
    {
        var explained = await fixture.Services.GetRequiredService<ReviewExplanations>().ExplainAsync(
            Review, "Guards", "Where the guards are.", [new ExplanationStepRequest("src/a.cs", 40, 40, "head", "Is this guarded?")], Ct);
        Repo.Write("src/a.cs", "new 1\nnew 2\n" + Content(60, change: 2));
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var created = await fixture.Comments.ReplyToStepAsync(Review, explained.ExplanationId, 0, "Yes, by the caller.", Ct);
        await fixture.Comments.SendAsync(Review, Ct);
        var result = await fixture.Services.GetRequiredService<FeedbackWaiter>().WaitAsync(Review, TimeSpan.FromSeconds(5), null, Ct);

        var thread = (await fixture.FindThreadAsync(created.Id))!;
        thread.Position!.Blob.ShouldBe(Review.Snapshot.FindFile("src/a.cs")!.HeadBlob);
        thread.Position.WorkingTree.ShouldBeTrue();
        thread.Anchor.WorkingTree.ShouldBeTrue();
        var reply = result.Comments.ShouldHaveSingleItem();
        reply.WorkingTree.ShouldBe(true);
        reply.Lines.ShouldBe([42, 42]);
        reply.Code.ShouldBe("line 40");
        var json = JsonSerializer.SerializeToElement(result, McpServerMode.JsonOptions).GetProperty("comments")[0];
        json.GetProperty("workingTree").GetBoolean().ShouldBeTrue();
    }

    private static string Content(int count, int change, int? alsoChange = null) =>
        CommentFixture.Lines(count, number => number == 1 ? "changed 1" : number == change || number == alsoChange ? $"edited {number}" : $"line {number}");
}
