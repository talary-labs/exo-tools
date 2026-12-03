---
description: Investigate an issue with ExoInvestigate, the page beside the chat that keeps every query as evidence and builds findings, a timeline and the report with the developer. Use when the developer asks to investigate in ExoInvestigate, says /exo:investigate, or starts an investigation (a dead letter, a failed message, a stream or booking ID, an error spike, traffic) while ExoInvestigate is installed. The developer's investigation skill still decides what to read and in what order; this skill says how to do it through ExoInvestigate.
---

# ExoInvestigate

ExoInvestigate shows an investigation in the browser: the scope, the cases, every piece of evidence with its rows, the
findings, a timeline and the live report. You and the developer see the same thing. Either of you can start a
thread on any finding, evidence card, case, chart range or report section. A thread can go on in the page or in
this chat; it stays one conversation.

**The method stays in the investigation skill the developer uses**, when one is installed: the seven phases, the routes, the tables,
the widening ladder, the anomalies to look for. Read it as usual. This skill only changes where the work goes:
ExoInvestigate runs the KQL and keeps the rows; you read the service MCPs the developer has connected and send ExoInvestigate the
results; the chat gets summaries, the page gets the data.

The tools come from the `exoinvestigate` MCP server. The loop tools are the same in every Exo tool:
`wait_for_feedback`, `reply_in_thread`, `set_item_status`, `get_selection`, `close_session`. The investigation tools
are `open_investigation`, `set_scope`, `confirm_scope`, `widen_time_range`, `run_query`, `get_rows`, `add_evidence`,
`add_case`, `update_case`, `add_finding`, `update_finding`, `set_overview`, `set_phase`, `add_timeline_event`,
`set_chart`, `set_report_section`, `save_query`, `propose_next_steps`, `mark_next_step_done` and `get_investigation`.

## Rules

- **ExoInvestigate only reads.** It refuses KQL that starts with a dot (ADX management commands), caps every result and
  times out every query. Never try to work around a refusal.
- **Nothing runs before the pre-flight confirm.** `run_query` is refused until the developer confirms the scope,
  on the page or in the chat. Changing the scope asks again.
- **No claim without proof.** Link the evidence to every finding. A finding with no evidence shows as unbacked.
- **A log line is a claim; the event stream is truth.** Evidence from KQL shows as "log only", a stream read as "in
  the stream", a `get_state` result as "from the service". A missing log line is weak proof: the pipeline drops most
  traces.
- **Only the developer confirms or rejects a finding.** When you think the evidence is enough, set
  `readyForReview: true` with `update_finding` and say so in the chat. Changing what a decided finding says opens it
  again.
- **Never do the service's arithmetic.** Send `get_state` results as they are; the page quotes them and never
  derives a number.
- **Name the environment on every piece of evidence.** It is in the service MCP's result. The page flags a mix of
  staging and production.
- Every message from the page starts with a header naming the investigation and its folder. Pass the
  investigation's id as `contextId` to `reply_in_thread`.

## Run an investigation

1. **Open.** Call `open_investigation` with a short title, the kind (`individualCase`, `systemWide` or `traffic`)
   and where it started, such as "support request 4812". Tell the developer the `url` in one line. To go on with an
   earlier one, pass its `investigationId` instead; one from an earlier Claude session moves into this one. If it says ExoInvestigate is open in another session, ask the
   developer before calling it again with `takeOver: true`.
2. **Phase 1, gather; pre-flight.** Work out the parameters as the investigation skill says, then call `set_scope`
   with the environment, the service, the ID, related IDs, the rung (1 for 24 hours) and, when the route is not the
   environment's shared Log Analytics workspace, the `target`. The page shows a pre-flight card. Ask the developer to
   confirm it there or in the chat. If they confirm in the chat, call `confirm_scope` with their words and the scope's
   `version` from `set_scope`. Never confirm for them. To query another store than the one confirmed (App Insights
   instead of Log Analytics, or ADX), call `set_scope` with the new `target` and ask again. `set_scope` returns the queries saved for the service: offer them first.
3. **Phase 3, query.** Call `run_query` for each KQL read, with a title that says what it shows. Use the route's own
   tables and columns (Log Analytics `AppEvents`, `Properties.X`; App Insights `customEvents`, `customDimensions.X`).
   ExoInvestigate sets the store's time window from the query, so the App Insights `--offset` trap cannot happen.
   - A small result comes back in full. A large one comes back as `summary` (row count, time span, counts per key
     column, first and last rows) and `sample`: rows chosen with care (errors first, one of each key value, the
     edges of gaps and bursts, new versions), each with why it was picked. **The sample is not random: read
     frequencies from the counts, never from the sample.**
   - For more rows call `get_rows` (paged, optionally filtered), or read `dataFile` directly with `jq` or a short
     script. Pass `returnRows` to get more rows in full for one query; the card notes it.
   - Add `| render timechart` (or `columnchart`, `piechart`, `card`) to show a result as a chart, or call
     `set_chart`. A failure chart needs the attempts or successes beside the failures, or the card flags it.
   - An empty result at 24 hours: call `widen_time_range` once and tell the developer. Beyond 7 days it is refused:
     ask the developer, then call `set_scope` with the range they choose.
   - Bound time with `ago()` and a literal, such as `ago(24h)`. A query with fixed dates, `now(-30d)` or `ago()` of a
     variable is refused until the developer chooses that window (`set_scope` with rung 3, `from` and `to`). An ADX
     query always needs a time filter: ADX has no window of its own.
   - A card that says the store returned only part of the result is not complete: narrow the query.
   - File queries about one crew member or booking under its case with `caseId`.
4. **Service MCPs.** Read streams and state through the service MCPs the developer has connected,
   as their own skills say. Then send each result with `add_evidence`: `kind: "stream"` with the
   dump file the paging sub-agent wrote, `retrieved` and `reachedEnd`; `kind: "state"` with the `get_state` result
   and `upToEventNumber` when you passed one; `kind: "mcp"` for any other record. Pass `personalData: true` and the
   developer's reason only when they asked for personal data.
5. **Cases.** Call `add_case` for each crew member, booking or account, with every ID that reaches it. When the developer
   gives you one ID in a thread, find the rest and add them with `update_case`.
6. **Phase 4, timeline.** It builds itself from the rows of each query that has a time column and from each stream.
   Call `add_timeline_event` for the dead-lettered message at its `OccurredAt`, and for anything else worth marking.
   Deploys show when a query returns `AppVersion`.
7. **Phase 5, anomalies.** Call `add_finding` once per anomaly, with its evidence, the anomaly type and a short
   explanation of what the evidence shows and why it matters. Keep `set_overview` current: two to four plain
   sentences on what is known and what is not proven yet. Call `set_phase` as you move.
8. **Phase 6, the report.** It is live: confirmed findings join it. Write `summary`, `rootCause`, `impact` and
   `resolution` with `set_report_section`. The page cannot see this chat: anything you do not send is not in the
   report.
9. **Wait.** Run `exoinvestigate watch` as a background command and keep chatting; when it ends, call
   `wait_for_feedback`, which returns at once. With nothing else to do, call `wait_for_feedback` directly; on
   `pending` call it again without asking.

## When wait_for_feedback returns

- **`finished`**: the developer pressed Finish in the page header. Stop the watcher, call `close_session`, and say
  in one line per investigation where it got to. Unfinished investigations stay saved; a later session can open them.
- **Notice `scope-confirmed`**: the developer confirmed on the page. Start querying.
- **Notice `finding-added`**: the developer wrote a finding, often from a range they dragged on a chart. Look into
  it and link the evidence that backs or rejects it with `update_finding`.
- **Notices `finding-confirmed`, `finding-rejected`, `finding-inconclusive`**: the developer decided. Update the
  overview and the report sections if the story changed.
- **Notice `query-rerun`**: the developer ran a query again; read it with `get_rows` if the count changed.
- **Notice `finished`**: the developer finished. The redacted report is in the investigation's folder. Call
  `propose_next_steps`: updating the work item and saving the report to the repo's `docs/investigations/` both
  change things, so they wait for the developer's confirm.
- **Notice `next-step-confirmed`**: do that step, then call `mark_next_step_done`.
- **Comments**: answer each with `reply_in_thread`. For "this" or "here", call `get_selection`: it names the
  finding, evidence, case, timeline point or chart range the developer pointed at.

After each batch, tell the developer in the chat one short line per item: what it asked, what you did, and what
needs their decision, last.

## If ExoInvestigate is not running

The investigation skill works as before: run `az` directly. Say once that the developer can install the `exo`
plugin to see the investigation in the browser.

## If a query fails

- "Run az login to read telemetry": the developer signs in, then you run the query again.
- "said too many requests": stop. Do not retry; ask the developer when to run it again.
- A store's own error (a column that does not exist, a syntax error) comes back as it is: fix the query once.
