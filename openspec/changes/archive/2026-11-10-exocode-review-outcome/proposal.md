# Give a review outcome when finishing a review of someone else's pull request

## Why

- When the developer reviews a colleague's pull request in ExoCode, the finish dialog offers "Request human review". That is wrong: the developer is the human reviewer.
- After the review, the developer posts the agreed comments, votes in Azure DevOps and completes the review on the team's tracker by hand.

## What changes

- ExoCode finds out whether the pull request was opened by the signed-in Azure DevOps user.
- On someone else's pull request, the finish dialog offers a review outcome in place of the checkbox: "I approve", "I approve with comments" or "I have comments for the author". None is chosen at the start, and the choice is not remembered. With none chosen, Finish only closes the review.
- The finish carries the outcome to the server, which keeps it with the finish. Reopen review clears it.
- `wait_for_feedback` and `get_review_status` return `reviewOutcome`. Every finish request also comes back with `nextSteps`: the steps the agent takes after `close_review`, in plain words.
- The skill tells the agent to post only the comments the developer agreed, set the vote that matches the outcome, and complete the review with the team's review skill (when one is installed). It reports one line per step.
- Before it opens someone else's pull request, the agent asks the developer whether to mark the pull request as theirs on the team's tracker, when such a skill is installed.
- ExoCode itself still never writes to Azure DevOps, and does not know about the tracker.

## Capabilities

- `exocode-review-comments`: the outcome in the finish dialog.
- `exocode-agent-review-tools`: `reviewOutcome` and `nextSteps` on the finish result and in the status.
- `exocode-agent-skill`: what the agent does with the outcome, and the tracker question before opening.
