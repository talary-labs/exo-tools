# Proposal

## Why

The review page was hard to read. The header packed the repo, branch, merge base, pull request, mode switch, progress and buttons into one crowded row. The pull request description was not shown at all, and its comments hid behind an "Overview" entry in the file list.

Approve was the only way to end a review from the page. It recorded an approval, which the developer did not always mean, and it left draft comments behind. Pull request comments also went stale until the developer clicked refresh.

## What Changes

- "Finish review" replaces Approve. It ends the review and sends any drafts with it. The agent handles those last comments, closes the review and sums up what it changed.
- The header has two rows, as on a GitHub pull request. The first row has the repo name, which opens the repo's web page in a new window, and the actions. The second row has the pull request state (Open, Draft or No PR), the branches, the mode switch, the refresh button and the viewed progress on the right. The merge base is no longer shown.
- Tabs sit under the header: Pull Request (description and comments), Changed Files, Whole Repo and Agent Notes. The open file stays the same when the developer moves between tabs.
- The file list marks the agent's notes and replies, the developer's own threads and pull request comments with different icons.
- Pull request comments are fetched again every five minutes while a page shows the review, and at once when the developer comes back to an old page. The refresh moves into the Pull Request tab as an icon.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `review-page`: the header, the tabs, the Pull Request tab, the file list markers and Finish review.
- `review-comments`: Finish review replaces Approve and sends drafts with it; a down arrow folds an expanded thread again.
- `agent-review-tools`: the finish status and the last comments sent with a finish.
- `agent-skill`: close the review once the developer finished it.
- `feedback-watch`: the watcher reports a finish.
- `azure-devops-pr-threads`: the Pull Request tab, the description, and the refetch while a page is open.

## Impact

- Server: a finish action that sends drafts, the repo web address, the pull request description and author, and a refetch of pull request comments in the refresh loop.
- MCP and skill: the `finished` status, `finished: true` on the last feedback, and closing the review after it.
- Page: the header, tabs, Pull Request and Agent Notes tabs, and file list markers.
