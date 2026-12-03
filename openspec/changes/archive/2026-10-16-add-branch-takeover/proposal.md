# Proposal

## Why

Each Claude Code session runs its own BranchView. When two sessions open a review of the same branch, each keeps its own copy of the comments and the last one to save wins, so comments are lost without any warning.

## What Changes

- A session that opens a review of a branch that another running session already has open is refused, with a clear message about the other session.
- The developer can choose to take the review over. The new session then has the review and its comments. The old session stops saving, its page says the review moved to another session, and its agent is told not to reopen it.
- Closing the browser tab does not free the branch. Ending the other session, or the agent closing its review, frees it. A session that crashed does not hold the branch.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `agent-review-tools`: refusing an open of a branch held by another session, and taking it over when the developer agrees.
- `local-review-server`: one session at a time saves a branch's review, and an old session stops saving once its review is taken over.
- `review-page`: the page of a review that was taken over says so and turns off commenting.

## Impact

- Server: a check of the branch's session file on open, on each refresh and before each save; a take-over option on open.
- MCP: a `takeOver` argument on `open_review`. CLI: `branchview open --take-over`.
- Page: the taken-over banner.
- Skill and server instructions: ask the developer before taking over.
