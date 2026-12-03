# exorelease-follow-ups: design notes

- Follow-ups live on the watch in the saved state. `MayRun` is true when the follow-up does not change things, or was
  confirmed.
- Outcome keys told to the agent are kept per watch: `failed:<stage key>`, `waiting:<stage key>`, `stuck:<stage key>`,
  `released`, `merged`. A watch the agent started records the keys true at that moment as told.
- A failure notice reads the last failed task log under the stage (`_apis/build/builds/<id>/logs/<logId>`, JSON lines)
  and keeps the last 60 lines without time stamps.
- Notice kinds: `watch-merged`, `watch-failed`, `watch-waitingForApproval`, `watch-stuck`, `watch-released`.
- `merged` comes from the pull request status the watch holds (`completed`), not from a merge message, so watches of
  a commit saved before the outcome existed get no late merged notice.
- ExoRelease calls `ExoSession.LimitNoticesToAgentContexts` at start and `AgentUses(repoId)` when a repo is opened.
  Held-back notices stay undelivered in the saved state. Page comments are not filtered.
