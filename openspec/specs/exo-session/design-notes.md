# exo-session: design notes

- `ExoSession` holds the contexts (`ExoContextInfo`), the conversation, the selection, `AgentWaiting` and `Closed`.
- `ContextLevel` serialises as `needs-you`, `waiting`, `in-progress`, `done`.
- `@exo/ui` `SessionTab` orders by level, colours the banner by `worstLevel`, and sums up with `levelSummary`.
- ExoRelease and ExoInvestigate keep their state in `%LOCALAPPDATA%\Exo\<tool>\sessions\<id>\state.json` (or under
  `$EXO_STATE_DIR`), with the claim in `claim.json` beside it. The id is `CLAUDE_CODE_SESSION_ID`; without it the tool
  folder itself is used, and state from before session folders shows as the earlier session `shared`.
- `SessionFolders` (platform) lists earlier sessions and prunes those unchanged for 30 days at claim. Moving takes an
  item out of the earlier state file and saves it, so an item is never in two sessions. A session whose claim names a
  running process is never moved from.
- ExoInvestigate keeps investigation files in `<tool>\investigations\<id>` and saved queries in
  `<tool>\saved-queries.json`, shared by every session.
- A taken-over process notices on its next refresh tick (30 seconds) and closes.
- ExoCode still keeps one review per branch in the repo's git folder; it has no Session tab yet.
