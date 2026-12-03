# Tasks

## 1. Agent presence on the server

- [x] 1.1 Add `AgentPresence` to `Exo.Platform` (count of waits, 5 second grace, change callback after the grace) and
  verify with unit tests: waiting while entered, still waiting inside the grace, not waiting after it, and one change
  only when a new wait enters inside the grace
- [x] 1.2 Use it in `ExoSession` and in both `AgentFeedback.WaitAsync` and `PeekAsync`, and verify a platform test that
  a peek makes `AgentWaiting` true
- [x] 1.3 Use it in ExoBranch's `OpenReview` for `FeedbackWaiter.WaitAsync` and `PeekAsync`, publishing the agent
  status event on each change, and verify an ExoBranch test that a peek makes the review's agent waiting

## 2. ExoBranch list of reviews

- [x] 2.1 Add `GET /api/reviews` with id, repo name, branch, base, worktree folder, closed and level, and verify with
  ExoBranch unit tests for a plain repo, a linked worktree and the three levels
- [x] 2.2 Update `exobranch-review-page` design notes with the route

## 3. Shared page parts

- [x] 3.1 Add `AgentStatus` and `agentActivity` to `@exo/ui` with the five values and meanings, and verify with tests
  for each value and for the explanation panel
- [x] 3.2 Add `ContextSwitcher` and `ToolHeader` to `@exo/ui`, with groups and hints, and verify with tests that an
  entry shows its kind, name, "needs you" and worktree hint, and that picking one calls back
- [x] 3.3 Move `.agent-icon` colour and the header styles into `exo.css`, and verify `npm test` passes

## 4. Pages

- [x] 4.1 ExoRelease: use `ToolHeader`, `ContextSwitcher` and `AgentStatus`; render the Conversation tab like
  ExoBranch; verify its tests and a screenshot
- [x] 4.2 ExoInsights: the same, with its environment chip; verify its tests
- [x] 4.3 ExoBranch: use `ToolHeader` with the review drop-down and session summary, keep the second row, map its
  activity onto the five values, show "Finished at" on the branch line, use the shared theme list, ask before leaving
  when a comment box holds text; verify its tests and a screenshot

## 5. Docs and checks

- [x] 5.1 Update `docs/design/exo-design-language.md` and the `open` and `branch` skills where they name statuses
- [x] 5.2 Run `./build.ps1` and `openspec validate --specs` and verify both pass
- [x] 5.3 Reinstall the local packages so the next Claude session runs the new build

## Workflow follow-up

- Archive the change with `openspec archive standard-tool-header` and commit, leaving `plugins/exo/.mcp.json` out.
