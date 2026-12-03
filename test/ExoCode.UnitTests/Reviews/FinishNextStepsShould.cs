using ExoCode.Reviews;

namespace ExoCode.UnitTests.Reviews;

public sealed class FinishNextStepsShould
{
    [Theory]
    [InlineData(ReviewOutcome.Approve, "Vote Approved (az repos pr set-vote --vote approve).", "as approved ")]
    [InlineData(ReviewOutcome.ApproveWithComments, "Vote Approved with suggestions", "as approved with comments ")]
    [InlineData(ReviewOutcome.CommentsForAuthor, "Do not vote.", "as reviewed with comments ")]
    public void NameTheVoteAndTheTrackerOutcome_ForAReviewOutcome(ReviewOutcome outcome, string vote, string tracked)
    {
        var steps = FinishNextSteps.For(new FinishChoices(Outcome: outcome)).ShouldNotBeNull();

        steps.ShouldContain(vote);
        steps.ShouldContain(tracked);
        steps.ShouldContain("a skill that tracks pull request reviews");
        steps.ShouldContain("Report one line per step");
    }

    [Fact]
    public void PostTheAgreedCommentsBeforeVoting()
    {
        var steps = FinishNextSteps.For(new FinishChoices(Outcome: ReviewOutcome.Approve)).ShouldNotBeNull();

        steps.IndexOf("Post to the pull request", StringComparison.Ordinal)
            .ShouldBeLessThan(steps.IndexOf("Vote Approved", StringComparison.Ordinal));
        steps.IndexOf("Vote Approved", StringComparison.Ordinal)
            .ShouldBeLessThan(steps.IndexOf("Complete the review", StringComparison.Ordinal));
    }

    [Fact]
    public void AskWhichCommentsToPost_WhenTheAuthorHasCommentsAndNoneWereAgreed()
    {
        FinishNextSteps.For(new FinishChoices(Outcome: ReviewOutcome.CommentsForAuthor))
            .ShouldNotBeNull().ShouldContain("if they agreed none, ask which to post first");
    }

    [Fact]
    public void OpenAPullRequestWithoutAHumanReview_WhenAskedForAPullRequest()
    {
        var steps = FinishNextSteps.For(new FinishChoices(CreatePullRequest: true)).ShouldNotBeNull();

        steps.ShouldContain("a skill that creates pull requests");
        steps.ShouldContain("Do not request a human review.");
    }

    [Fact]
    public void GiveNoSteps_WhenTheDeveloperAskedForNothing() =>
        FinishNextSteps.For(FinishChoices.None).ShouldBeNull();
}
