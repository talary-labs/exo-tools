# Proposal

## Why

The job is to let the engineer follow everything one agent session does, across tools and repos, without learning each
page again. Today each tool draws its own header. ExoRelease and ExoInsights have a context drop-down, but ExoBranch
shows one review per page with no way to reach the session's other reviews. The agent status differs between tools, has
no explanation in ExoRelease and ExoInsights, and says "Agent is not waiting" while the agent is in fact waiting through
its background watcher. ExoRelease's Conversation tab is laid out differently from ExoBranch's, which is the original.

## What Changes

- One header for every tool: the tool's mark and name, a drop-down of the session's work, a short session summary, the
  theme list, the agent status and Send to agent.
- ExoBranch's drop-down lists every piece of work the session can review: one entry for each repo and branch, with the
  worktree folder named when the branch is checked out in a linked worktree. Picking an entry opens that review.
- ExoRelease lists one entry per repo, ExoInsights one per investigation, in the same drop-down.
- One agent status for every tool with five values: Agent is waiting, Agent is working, Sent, not taken yet, Agent is
  not waiting, and Closed. Clicking it explains each value in every tool.
- The agent counts as waiting while its background watcher runs, not only while it blocks on a wait.
- ExoBranch's "Finished at <commit>" moves out of the agent status into the branch line. "Review moved" folds into
  Closed.
- The Conversation tab looks like ExoBranch's in every tool: the same width and padding, and the agent's mark in Claude
  orange.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exo-design-language`: the page frame is one shared header, and the agent status is one shared status with five
  values and an explanation panel.
- `exo-session`: the context switcher lists each piece of work with its kind, and ExoBranch takes part.
- `exo-conversation`: a running watcher counts as the agent waiting; the Conversation tab looks the same in every tool.
- `exobranch-review-page`: the header uses the shared frame with a review drop-down; the agent activity uses the five
  shared values; a finished review shows its finish on the branch line.

## Impact

- `Exo.Platform`: how the session knows the agent is waiting.
- `ExoBranch`: a list of the session's reviews for the page, and its watcher counted as waiting.
- `@exo/ui`: new shared header and agent status parts, styles moved from ExoBranch.
- The three tool pages and their tests.
