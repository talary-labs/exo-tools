namespace ExoCode.Reviews;

/// <summary>The steps the agent takes after close_review for what the developer asked with Finish review.</summary>
public static class FinishNextSteps
{
    private const string Report =
        " Report one line per step: what you did, and whether it is done, skipped or failed."
        + " If a step fails or is refused, give its message, stop, and ask before trying another way.";

    /// <summary>The steps in plain words; null when the developer asked for nothing.</summary>
    public static string? For(FinishChoices choices)
    {
        if (choices.Outcome is { } outcome)
        {
            return OutcomeSteps(outcome);
        }

        if (choices.RequestHumanReview)
        {
            return "After close_review, request a human review of the pull request the way the developer's team does:"
                + " a skill that tracks pull request reviews when one is installed, otherwise the developer's instructions or another skill,"
                + " otherwise ask the developer." + Report;
        }

        if (choices.CreatePullRequest)
        {
            return "After close_review, open a pull request for the branch the way the developer's team does:"
                + " a skill that creates pull requests when one is installed, otherwise the developer's instructions or another skill,"
                + " otherwise ask the developer. Do not request a human review. Give the developer its link." + Report;
        }

        return null;
    }

    private static string OutcomeSteps(ReviewOutcome outcome)
    {
        var (vote, tracked) = outcome switch
        {
            ReviewOutcome.Approve => ("Vote Approved (az repos pr set-vote --vote approve).", "approved"),
            ReviewOutcome.ApproveWithComments =>
                ("Vote Approved with suggestions (az repos pr set-vote --vote approve-with-suggestions).", "approved with comments"),
            _ => ("Do not vote.", "reviewed with comments"),
        };
        var comments = outcome == ReviewOutcome.CommentsForAuthor
            ? "Post to the pull request only the comments the developer agreed to post; if they agreed none, ask which to post first."
            : "Post to the pull request only the comments the developer agreed to post, if any.";

        return $"After close_review, in this order: 1. {comments} 2. {vote}"
            + $" 3. Complete the review as {tracked} the way the developer's team does: a skill that tracks pull request reviews"
            + " when one is installed, otherwise the developer's instructions or another skill, otherwise skip this step." + Report;
    }
}
