# exoinvestigate-investigation: design notes

- State lives in `%LOCALAPPDATA%\Exo\exoinvestigate\state.json` (`EXO_STATE_DIR` overrides). Each investigation has a
  folder `investigations/<id>/` holding `evidence/<evidence id>.json` (saved rows), `<id>.raw.json` (a service MCP
  result as sent) and `report.md`. One process claims the state with `claim.json`, as in ExoRelease.
- The context header comes from `ExoContextInfo`: kind `investigation`, label the title, location the folder, facts
  environment, service and id.
- Pre-flight states: none (null), `waiting`, `confirmed`; `confirmedHow` is `page` or `in the chat: "<words>"`.
  Confirming on the page sends the agent a `scope-confirmed` notice.
- Widening ladder: rung 1 is 24 hours, rung 2 is 7 days, rung 3 is a range with a start the engineer chose. A query's
  widest `ago()` above 24 hours and up to 7 days moves rung 1 to rung 2; above 7 days it is refused unless the scope
  is rung 3. Retention is 90 days (`InsightsOptions.Retention`).
- Default route: the environment's shared Log Analytics workspace (`prd` 88888888-..., `stg` 77777777-...), the same
  as the investigation skill's Route 1.
- Session levels: needs-you (scope waiting, a finding ready for review, a next step to confirm, an agent thread
  waiting), in-progress (otherwise, while open), done (finished).
- Page: `/investigate?investigation=<id>&tab=session|report|conversation`; the tree is local page state.
