using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewStateStoreShould : IDisposable
{
    private static readonly DateTime At = new(2026, 10, 15, 10, 5, 0, DateTimeKind.Utc);

    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public void KeepEveryField_WhenSavedAndLoaded()
    {
        var store = Store();
        var state = FullState();

        store.Save(state);
        var loaded = Store().Load();

        JsonSerializer.Serialize(loaded, ReviewStateStore.JsonOptions)
            .ShouldBe(JsonSerializer.Serialize(state, ReviewStateStore.JsonOptions));
        loaded.Threads.ShouldHaveSingleItem().Comments.ShouldHaveSingleItem().State.ShouldBe(CommentState.Sent);
        loaded.Finished.ShouldBe(new ReviewFinish(At, "9c1e2f07"));
        loaded.LastAgentView.ShouldNotBeNull().Files["src/a.cs"].ShouldBe("8ab686e");
    }

    [Fact]
    public void WriteTheDocumentedShape()
    {
        var store = Store();

        store.Save(FullState());

        using var document = JsonDocument.Parse(File.ReadAllText(store.FilePath));
        var root = document.RootElement;
        root.GetProperty("version").GetInt32().ShouldBe(2);
        root.GetProperty("branch").GetString().ShouldBe("feature/x");
        var thread = root.GetProperty("threads")[0];
        thread.GetProperty("side").GetString().ShouldBe("head");
        thread.GetProperty("anchor").GetProperty("startLine").GetInt32().ShouldBe(40);
        thread.GetProperty("position").GetProperty("startLine").GetInt32().ShouldBe(43);
        var comment = thread.GetProperty("comments")[0];
        comment.GetProperty("author").GetString().ShouldBe("developer");
        comment.GetProperty("state").GetString().ShouldBe("sent");
        root.GetProperty("batches")[0].GetProperty("kind").GetString().ShouldBe("feedback");
        root.GetProperty("batches")[0].GetProperty("deliveredAt").ValueKind.ShouldBe(JsonValueKind.Null);
        root.GetProperty("approval").GetProperty("head").GetString().ShouldBe("9c1e2f07");
        root.GetProperty("batches")[1].GetProperty("kind").GetString().ShouldBe("approval");
        root.GetProperty("closed").GetBoolean().ShouldBeFalse();
        root.GetProperty("lastAgentView").GetProperty("head").GetString().ShouldBe("47be001c");
    }

    [Fact]
    public void UpgradeAVersionOneFile_KeepingTheViewedTicks()
    {
        var store = Store();
        WriteRaw(store, """{ "version": 1, "branch": "feature/x", "viewed": { "a.cs": "1", "b.cs": "2", "c.cs": "3", "d.cs": "4" } }""");

        var state = store.Load();

        state.Version.ShouldBe(2);
        state.Viewed.Count.ShouldBe(4);
        state.Threads.ShouldBeEmpty();
        state.Batches.ShouldBeEmpty();
        state.Finished.ShouldBeNull();
        state.Closed.ShouldBeFalse();
        state.LastAgentView.ShouldBeNull();
    }

    [Fact]
    public void WriteAnUpgradedFileAsVersionTwo_OnTheNextSave()
    {
        var store = Store();
        WriteRaw(store, """{ "version": 1, "branch": "feature/x", "viewed": { "a.cs": "1" } }""");

        store.Save(store.Load());

        File.ReadAllText(store.FilePath).ShouldContain("\"version\": 2");
    }

    [Fact]
    public void RefuseAFileFromANewerVersion_AndLeaveItAlone()
    {
        var store = Store();
        const string newer = """{ "version": 3, "branch": "feature/x" }""";
        WriteRaw(store, newer);

        var exception = Should.Throw<ExoCodeException>(store.Load);

        exception.Message.ShouldBe("This review was saved by a newer ExoCode. Update the tool.");
        File.ReadAllText(store.FilePath).ShouldBe(newer);
    }

    [Fact]
    public void SetAsideAFileWhoseVersionIsNotAWholeNumber()
    {
        var store = new ReviewStateStore(temp.Path, "feature/x", NullLogger.Instance);
        WriteRaw(store, "{ \"version\": 1.5 }");

        var state = store.Load();

        state.Viewed.ShouldBeEmpty();
        File.Exists(store.FilePath).ShouldBeFalse();
    }

    [Fact]
    public void SetAsideACorruptFile_AndStartEmpty()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 15, 10, 12, 3, TimeSpan.Zero));
        var store = new ReviewStateStore(temp.Path, "feature/x", NullLogger.Instance, time);
        WriteRaw(store, "{ not json");

        var state = store.Load();

        state.Viewed.ShouldBeEmpty();
        File.Exists(store.FilePath).ShouldBeFalse();
        File.ReadAllText(Path.Combine(temp.Path, "exocode", "feature-x.corrupt-20261015101203.json")).ShouldBe("{ not json");
    }

    [Fact]
    public void SaveUnderTheGitFolderWithASlugOfTheBranch()
    {
        var store = new ReviewStateStore(temp.Path, "feature/x y", NullLogger.Instance);

        store.Save(ReviewState.Empty("feature/x y"));

        store.FilePath.ShouldBe(Path.Combine(temp.Path, "exocode", "feature-x-y.json"));
        Directory.GetFiles(Path.Combine(temp.Path, "exocode")).ShouldBe([store.FilePath]);
    }

    [Fact]
    public void StartEmpty_WhenNothingIsSaved() => Store().Load().Viewed.ShouldBeEmpty();

    [Theory]
    [InlineData("exobranch")]
    [InlineData("premerge")]
    public void KeepThreadsSavedUnderAnOldName(string oldName)
    {
        var legacy = Directory.CreateDirectory(Path.Combine(temp.Path, oldName)).FullName;
        File.WriteAllText(
            Path.Combine(legacy, "feature-x.json"),
            $$"""{ "version": 2, "branch": "feature/x", "threads": [ { "id": "t_0001", "source": "{{oldName}}", "file": "a.cs" } ] }""");

        var thread = Store().Load().Threads.ShouldHaveSingleItem();

        thread.Source.ShouldBe(ReviewThread.ExoCodeSource);
        Directory.Exists(legacy).ShouldBeFalse();
        File.Exists(Path.Combine(temp.Path, "exocode", "feature-x.json")).ShouldBeTrue();
    }

    [Fact]
    public void LeaveTheOldFolder_WhenTheNewOneExists()
    {
        Directory.CreateDirectory(Path.Combine(temp.Path, "premerge"));
        Directory.CreateDirectory(Path.Combine(temp.Path, "exocode"));

        ReviewStateStore.FolderFor(temp.Path).ShouldBe(Path.Combine(temp.Path, "exocode"));

        Directory.Exists(Path.Combine(temp.Path, "premerge")).ShouldBeTrue();
    }

    private ReviewStateStore Store() => new(temp.Path, "feature/x", NullLogger.Instance);

    private static void WriteRaw(ReviewStateStore store, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath, json);
    }

    private static ReviewState FullState() => new()
    {
        Branch = "feature/x",
        Viewed = new Dictionary<string, string> { ["src/a.cs"] = "8ab686e" },
        Threads =
        [
            new ReviewThread
            {
                Id = "t_7f3a9c2b1d",
                File = "src/a.cs",
                Side = ReviewSide.Head,
                Anchor = new ThreadAnchor { Commit = "47be001c", File = "src/a.cs", StartLine = 40, EndLine = 42, Code = "if (x)\n{\n}" },
                Position = new ThreadPosition { Commit = "9c1e2f07", File = "src/a.cs", StartLine = 43, EndLine = 45 },
                Resolved = true,
                CreatedAt = At,
                Comments =
                [
                    new ReviewComment
                    {
                        Id = "c_19bd02e4aa",
                        Author = CommentAuthor.Developer,
                        Body = "Use a guard clause.",
                        State = CommentState.Sent,
                        Commit = "47be001c",
                        BatchId = "b_0001",
                        CreatedAt = At,
                        UpdatedAt = At,
                    },
                ],
            },
        ],
        Batches =
        [
            new FeedbackBatch { Id = "b_0001", Kind = BatchKind.Feedback, CreatedAt = At, Head = "47be001c", CommentIds = ["c_19bd02e4aa"] },
            new FeedbackBatch { Id = "b_0002", Kind = BatchKind.Finish, CreatedAt = At, Head = "9c1e2f07", DeliveredAt = At },
        ],
        Finished = new ReviewFinish(At, "9c1e2f07"),
        LastAgentView = new AgentView("47be001c", new Dictionary<string, string?> { ["src/a.cs"] = "8ab686e" }, ["t_1"]),
    };

    [Fact]
    public void KeepTheHumanReviewRequest_WhenSavedAndLoaded()
    {
        var store = Store();
        var state = FullState();
        state.Finished = new ReviewFinish(At, "9c1e2f07", true);
        state.Batches[^1].RequestHumanReview = true;

        store.Save(state);
        var loaded = Store().Load();

        loaded.Finished.ShouldBe(new ReviewFinish(At, "9c1e2f07", true));
        loaded.Batches[^1].RequestHumanReview.ShouldBeTrue();
        File.ReadAllText(store.FilePath).ShouldContain("\"requestHumanReview\": true");
    }

    [Fact]
    public void KeepThePullRequestRequest_WhenSavedAndLoaded()
    {
        var store = Store();
        var state = FullState();
        state.Finished = new ReviewFinish(At, "9c1e2f07", CreatePullRequest: true);
        state.Batches[^1].CreatePullRequest = true;

        store.Save(state);
        var loaded = Store().Load();

        loaded.Finished.ShouldBe(new ReviewFinish(At, "9c1e2f07", CreatePullRequest: true));
        loaded.Batches[^1].CreatePullRequest.ShouldBeTrue();
        File.ReadAllText(store.FilePath).ShouldContain("\"createPullRequest\": true");
    }

    [Fact]
    public void KeepTheOutcome_WhenSavedAndLoaded()
    {
        var store = Store();
        var state = FullState();
        state.Finished = new ReviewFinish(At, "9c1e2f07", Outcome: ReviewOutcome.CommentsForAuthor);
        state.Batches[^1].Outcome = ReviewOutcome.CommentsForAuthor;

        store.Save(state);
        var loaded = Store().Load();

        loaded.Finished.ShouldBe(new ReviewFinish(At, "9c1e2f07", Outcome: ReviewOutcome.CommentsForAuthor));
        loaded.Batches[^1].Outcome.ShouldBe(ReviewOutcome.CommentsForAuthor);
        File.ReadAllText(store.FilePath).ShouldContain("\"outcome\": \"commentsForAuthor\"");
    }

    [Fact]
    public void LeaveOutTheHumanReviewRequest_WhenNotAsked()
    {
        var store = Store();

        store.Save(FullState());

        File.ReadAllText(store.FilePath).ShouldNotContain("requestHumanReview");
        File.ReadAllText(store.FilePath).ShouldNotContain("createPullRequest");
    }

    [Fact]
    public void ReadAFinishSavedWithoutTheHumanReviewRequest_AsNotAsked()
    {
        var store = Store();
        WriteRaw(store, """
            {
              "version": 2,
              "branch": "feature/x",
              "batches": [ { "id": "b_0001", "kind": "approval", "createdAt": "2026-10-15T10:05:00Z", "head": "9c1e2f07", "commentIds": [] } ],
              "approval": { "at": "2026-10-15T10:05:00Z", "head": "9c1e2f07" }
            }
            """);

        var state = store.Load();

        state.Finished.ShouldBe(new ReviewFinish(At, "9c1e2f07"));
        state.Finished!.RequestHumanReview.ShouldBeFalse();
        state.Finished.CreatePullRequest.ShouldBeFalse();
        state.Batches.ShouldHaveSingleItem().RequestHumanReview.ShouldBeFalse();
        state.Batches[0].CreatePullRequest.ShouldBeFalse();
    }
}
