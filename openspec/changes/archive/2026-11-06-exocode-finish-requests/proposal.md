# Request a human review or create a pull request on Finish review

## Why

- Copied from BranchView, where it shipped in PR 115615.
- When the developer finishes an ExoCode review, the branch often goes straight to a human reviewer. Today they then open the team's review tracker and request the review by hand, or open the pull request by hand when there is none yet.

## What changes

- Finish review opens a dialog in place of the inline confirm. It says what will happen, how many drafts go with the finish, and has a "Request human review" checkbox.
- When the branch has no pull request, the checkbox reads "Create pull request" instead. The agent then only opens the pull request and does not request a human review, because the AI reviewer comments first.
- Each checkbox remembers the developer's last choice on its own, and is off the first time.
- The finish carries the choice to the server, which keeps it with the finish. Reopen review clears it.
- `wait_for_feedback` returns `requestHumanReview: true` or `createPullRequest: true` on the finish. The skill tells the agent to close the review, then do what was asked the way the developer's team does: a skill that tracks pull request reviews or creates pull requests, when one is installed, otherwise the developer's instructions or another skill, otherwise by asking the developer.

## Capabilities

- `exocode-review-comments`: the finish dialog and the stored choices.
- `exocode-agent-review-tools`: the flags on the finish result and in the status.
- `exocode-agent-skill`: what the agent does with each flag.
