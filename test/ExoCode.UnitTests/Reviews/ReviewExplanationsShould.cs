using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewExplanationsShould : IAsyncLifetime
{
    private const string Note = "Retries happen here, three times with backoff";

    private CommentFixture fixture = null!;

    private ReviewExplanations Explanations => fixture.Services.GetRequiredService<ReviewExplanations>();

    private OpenReview Review => fixture.Review;

    private string PageAddress => $"http://127.0.0.1:5173/reviews/{Review.Id}";

    public async ValueTask InitializeAsync() => fixture = await CommentFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SaveTheExplanation_AndReturnALinkPerStep()
    {
        var result = await ExplainAsync(Step("src/a.cs", 40, 52), Step("src/b.cs", 3, 3, note: "Called from here"));

        result.ExplanationId.ShouldStartWith("x_");
        result.PageOpen.ShouldBeFalse();
        result.Links.ShouldBe([$"{PageAddress}?file=src/a.cs&lines=40-52&side=head", $"{PageAddress}?file=src/b.cs&lines=3&side=head"]);
        var explanation = (await Explanations.ListAsync(Review, Ct)).ShouldHaveSingleItem();
        (explanation.Id, explanation.Title, explanation.Summary).ShouldBe((result.ExplanationId, "How retries work", "Three tries."));
        explanation.Steps[0].ShouldBe(new ExplanationStepView(
            0, "src/a.cs", "head", 40, 52, Note, string.Join('\n', Enumerable.Range(40, 13).Select(number => $"line {number}")), false, null));
        explanation.Steps[1].ShouldBe(new ExplanationStepView(1, "src/b.cs", "head", 3, 3, "Called from here", "line 3", false, null));
    }

    [Fact]
    public async Task TellTheOpenPage_AndSayItIsOpen()
    {
        using var page = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        var result = await ExplainAsync(Step("src/a.cs", 1, 1));

        result.PageOpen.ShouldBeTrue();
        page.Reader.TryRead(out var updated).ShouldBeTrue();
        updated.ShouldBe(new ExplanationsUpdated(Review.Id, 1));
        page.Reader.TryRead(out var pointed).ShouldBeTrue();
        pointed.ShouldBe(AgentPointed.AtExplanation(Review.Id, result.ExplanationId, "How retries work"));
    }

    [Fact]
    public async Task ListTheExplanationsNewestFirst()
    {
        var first = await ExplainAsync(Step("src/a.cs", 1, 1));
        var second = await ExplainAsync(Step("src/a.cs", 2, 2));

        (await Explanations.ListAsync(Review, Ct)).Select(explanation => explanation.Id).ShouldBe([second.ExplanationId, first.ExplanationId]);
    }

    [Fact]
    public async Task KeepTheExplanation_WhenANewSessionOpensTheReview()
    {
        var result = await ExplainAsync(Step("src/a.cs", 40, 52));

        using var nextSession = Services();
        var registry = nextSession.GetRequiredService<ReviewRegistry>();
        var reopened = registry.Find((await registry.OpenAsync(fixture.Repo.Root, null, null, Ct)).Id)!;

        var explanation = (await nextSession.GetRequiredService<ReviewExplanations>().ListAsync(reopened, Ct)).ShouldHaveSingleItem();
        explanation.Id.ShouldBe(result.ExplanationId);
        explanation.Steps.ShouldHaveSingleItem().Note.ShouldBe(Note);
    }

    [Fact]
    public async Task RemoveTheExplanation_WhenDismissed()
    {
        var result = await ExplainAsync(Step("src/a.cs", 1, 1));
        using var page = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        await Explanations.DismissAsync(Review, result.ExplanationId, Ct);

        (await Explanations.ListAsync(Review, Ct)).ShouldBeEmpty();
        page.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBe(new ExplanationsUpdated(Review.Id, 0));
        (await Should.ThrowAsync<ReviewRequestException>(() => Explanations.DismissAsync(Review, result.ExplanationId, Ct)))
            .Code.ShouldBe("explanation-not-found");
    }

    [Fact]
    public async Task ShowWhatAnotherSessionChanged_WhenAClosedReviewOpensAgain()
    {
        // Arrange
        var result = await ExplainAsync(Step("src/a.cs", 1, 1));
        await fixture.Registry.CloseAsync(Review, Ct);
        using (var other = Services())
        {
            var otherRegistry = other.GetRequiredService<ReviewRegistry>();
            var otherReview = otherRegistry.Find((await otherRegistry.OpenAsync(fixture.Repo.Root, null, null, Ct)).Id)!;
            await other.GetRequiredService<ReviewComments>().ReplyToStepAsync(otherReview, result.ExplanationId, 0, "Why once?", Ct);
            await other.GetRequiredService<ReviewExplanations>().DismissAsync(otherReview, result.ExplanationId, Ct);
            await otherRegistry.CloseAsync(otherReview, Ct);
        }

        // Act
        var reopened = fixture.Registry.Find((await fixture.Registry.OpenAsync(fixture.Repo.Root, null, null, Ct)).Id)!;

        // Assert
        (await Explanations.ListAsync(reopened, Ct)).ShouldBeEmpty();
        using (await reopened.LockAsync(Ct))
        {
            reopened.State.Threads.ShouldHaveSingleItem().Comments.Select(comment => comment.Body).ShouldBe([Note, "Why once?"]);
        }
    }

    [Fact]
    public async Task RefuseMoreThan12Steps()
    {
        var steps = Enumerable.Range(1, 13).Select(line => Step("src/a.cs", line, line)).ToArray();

        var refused = await Should.ThrowAsync<ReviewRequestException>(() => ExplainAsync(steps));

        refused.Code.ShouldBe("invalid-steps");
        refused.Message.ShouldContain("at most 12");
    }

    [Fact]
    public async Task RefuseAnExplanationWithoutSteps()
    {
        var refused = await Should.ThrowAsync<ReviewRequestException>(() => ExplainAsync());

        refused.Code.ShouldBe("invalid-steps");
    }

    [Theory]
    [InlineData(121, 10, 10)]
    [InlineData(10, 4001, 10)]
    [InlineData(10, 10, 1001)]
    [InlineData(0, 10, 10)]
    public async Task RefuseTextThatIsEmptyOrTooLong(int titleLength, int summaryLength, int noteLength)
    {
        var refused = await Should.ThrowAsync<ReviewRequestException>(() => Explanations.ExplainAsync(
            Review, new string('t', titleLength), new string('s', summaryLength), [Step("src/a.cs", 1, 1, note: new string('n', noteLength))], Ct));

        refused.Code.ShouldBe("invalid-explanation");
        (await Explanations.ListAsync(Review, Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseAStepOnAFileNotInTheReview_NamingIt()
    {
        var refused = await Should.ThrowAsync<ReviewRequestException>(() => ExplainAsync(Step("src/missing.cs", 1, 1)));

        refused.Code.ShouldBe("invalid-file");
        refused.Message.ShouldContain("src/missing.cs");
    }

    [Fact]
    public async Task RefuseThe21stExplanation()
    {
        for (var number = 1; number <= ReviewExplanations.MaxExplanations; number++)
        {
            await ExplainAsync(Step("src/a.cs", number, number));
        }

        var refused = await Should.ThrowAsync<ReviewRequestException>(() => ExplainAsync(Step("src/a.cs", 1, 1)));

        refused.Code.ShouldBe("explanation-limit");
        refused.Message.ShouldContain("dismiss");
    }

    [Fact]
    public async Task RefuseToExplain_WhenTheReviewIsClosed()
    {
        await fixture.Registry.CloseAsync(Review, Ct);

        (await Should.ThrowAsync<ReviewRequestException>(() => ExplainAsync(Step("src/a.cs", 1, 1)))).Code.ShouldBe("review-closed");
    }

    [Fact]
    public async Task FollowTheLines_WhenTwoLinesAreCommittedAboveThem()
    {
        await fixture.Registry.SetModeAsync(Review, ReviewMode.Committed, Ct);
        await ExplainAsync(Step("src/a.cs", 40, 52));

        fixture.Repo.Write("src/a.cs", "new 1\nnew 2\n" + Content()).Commit();
        await fixture.Registry.RefreshAsync(Review, Ct);

        var step = (await Explanations.ListAsync(Review, Ct)).ShouldHaveSingleItem().Steps.ShouldHaveSingleItem();
        (step.StartLine, step.EndLine, step.Changed).ShouldBe((42, 54, false));
    }

    [Fact]
    public async Task SayTheLinesChangedAndKeepTheSavedOnes_WhenAnExplainedLineIsCommitted()
    {
        await fixture.Registry.SetModeAsync(Review, ReviewMode.Committed, Ct);
        await ExplainAsync(Step("src/a.cs", 40, 52));

        fixture.Repo.Write("src/a.cs", Content(change: 45)).Commit();
        await fixture.Registry.RefreshAsync(Review, Ct);

        var step = (await Explanations.ListAsync(Review, Ct)).ShouldHaveSingleItem().Steps.ShouldHaveSingleItem();
        (step.StartLine, step.EndLine, step.Changed).ShouldBe((40, 52, true));
        step.Code.ShouldContain("line 45");
    }

    [Fact]
    public async Task FollowTheLines_WhenTwoLinesAreSavedAboveThemInTheWorkingTree()
    {
        fixture.Repo.Write("src/a.cs", Content(change: 2));
        await fixture.Registry.RefreshNowAsync(Review, Ct);
        await ExplainAsync(Step("src/a.cs", 40, 52));

        fixture.Repo.Write("src/a.cs", "new 1\nnew 2\n" + Content(change: 2));
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var step = (await Explanations.ListAsync(Review, Ct)).ShouldHaveSingleItem().Steps.ShouldHaveSingleItem();
        (step.StartLine, step.EndLine, step.Changed).ShouldBe((42, 54, false));
    }

    [Fact]
    public async Task StopSayingTheLinesChanged_WhenTheLineIsPutBack()
    {
        await ExplainAsync(Step("src/a.cs", 40, 52));
        fixture.Repo.Write("src/a.cs", Content(change: 45));
        await fixture.Registry.RefreshNowAsync(Review, Ct);
        (await Explanations.ListAsync(Review, Ct))[0].Steps[0].Changed.ShouldBeTrue();

        fixture.Repo.Write("src/a.cs", Content());
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        (await Explanations.ListAsync(Review, Ct))[0].Steps[0].Changed.ShouldBeFalse();
    }

    [Fact]
    public async Task LeaveExplanationsOutOfTheFeedback()
    {
        await ExplainAsync(Step("src/a.cs", 10, 12));
        await fixture.ThreadAsync(1, 1, body: "Rename this.");

        var batch = await fixture.Comments.SendAsync(Review, Ct);

        batch.CommentCount.ShouldBe(1);
    }

    private Task<ExplainResult> ExplainAsync(params ExplanationStepRequest[] steps) =>
        Explanations.ExplainAsync(Review, "How retries work", "Three tries.", steps, Ct);

    private static ExplanationStepRequest Step(string file, int startLine, int endLine, string side = "head", string note = Note) =>
        new(file, startLine, endLine, side, note);

    /// <summary>The fixture's <c>src/a.cs</c> on the branch, with up to two more lines edited.</summary>
    private static string Content(int? change = null, int? alsoChange = null) =>
        CommentFixture.Lines(60, number => number == 1 ? "changed 1" : number == change || number == alsoChange ? $"edited {number}" : $"line {number}");
}
