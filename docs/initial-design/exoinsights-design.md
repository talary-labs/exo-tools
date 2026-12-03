# ExoInsights: Design

Oct 22, 2026 · Marc Talary. Exported from the Claude doc https://claude.ai/artifact/NeeQKjtYAYWjz7ssKiVn4x on 2026-10-26.

## Purpose

ExoInsights is a local web page that sits beside a Claude Code session. You and the agent use it to investigate a
system issue, a single customer case or traffic patterns.

Today an investigation skill already runs these investigations in the terminal. The data and the reasoning stay in the
chat. They are hard to see, check and share. ExoInsights adds a shared UI to the investigation. It does not replace the
skill.

## The pattern

ExoInsights uses the same pattern as ExoBranch. The chat holds the talk. The UI holds the thing you both point at.
Context flows both ways.

- **One process.** The tool runs as an MCP server on stdio. It starts a local web server on first use.
- **The agent waits for you.** A blocking wait returns when you act in the UI.
- **Live updates.** The page gets changes from the server over Server-Sent Events.
- **Local and secure.** The server listens on 127.0.0.1 only. Every request carries a session token.
- **State is saved.** An investigation can be closed and resumed.

These parts come from the shared platform. See Companion Tools: Shared Platform.

## Findings

A finding is one statement with its proof attached. It is the basic unit of an investigation. For example: "Docking
callbacks failed for 14 minutes after the 10:02 deploy."

| Part | What it holds |
| --- | --- |
| Statement | One short claim, in plain words |
| Evidence | One or more pieces of proof: query or call, saved result, chart |
| Author | You or the agent |
| Status | Open, confirmed, rejected or inconclusive |
| Thread | Replies between you and the agent |

**No claim without proof.** When the agent states a number or a cause, it links the evidence. A finding with no
evidence shows as "unbacked". You can see weak claims at once.

**Only you confirm.** The agent can make and update findings. Only the human can set a finding to confirmed.

**You make findings too.** Drag over a spike or mark rows, and write a note. The agent then adds evidence.

**Rejected findings stay.** They show what you ruled out. This is useful in an incident review.

**Inconclusive is a real result.** A finding is inconclusive when the evidence is not enough to confirm or reject it. A
whole investigation can end inconclusive too. This is better than a weak claim. The idea comes from
[Datadog Bits AI SRE](https://docs.datadoghq.com/bits_ai/bits_ai_sre/investigate_issues).

## Evidence sources

Evidence can come from any read the investigation skill already uses. ExoInsights runs KQL itself. The agent runs service
MCP calls and sends their results to ExoInsights. See How data flows.

| Source | Example | Reruns the same later? |
| --- | --- | --- |
| KQL on ADX or App Insights | Error rate per minute for a service | Yes, for a fixed time range |
| Service MCP record read | One crew member's booking record | No, the record can change |
| Service MCP aggregate at a point in time | Active bookings per region as at 09:00 | Yes |

Each piece of evidence saves the source, the call, the parameters, the result and an "as at" time.

**Who stays in charge:** the investigation skill decides what to query and in what order. ExoInsights only runs and stores.
New service MCPs work at once, with no change to ExoInsights.

**Save the data, not only the query.** Logs expire after the retention period. The evidence must still show in six
months.

**Remember useful queries.** When a query helps, you can save it against the service. The next investigation on that
service offers it first. Datadog Bits AI SRE does the same for alerts.

## How data flows

Today the agent runs each query with `az`, and the full JSON result comes back into the chat. With ExoInsights, large
data goes to the page, and only summaries go to the chat.

| Source | Who runs it | How |
| --- | --- | --- |
| Log Analytics | ExoInsights | With the engineer's `az` sign-in |
| App Insights | ExoInsights | With the engineer's `az` sign-in |
| ADX | ExoInsights | With the engineer's `az` sign-in, using a token for the cluster: `az account get-access-token --resource https://<cluster>.kusto.windows.net` |
| Service MCPs | The agent | Through the MCP gateway, with the OAuth sign-in in the Claude Code session. Long streams go to a dump file, as the stream reading skill already does. ExoInsights loads the file |

**The route per service:** ExoInsights does not assume where a service logs. If the service has an MCP, its
`service-info` resource names the route. If not, ExoInsights falls back to Log Analytics or the shared workbook map.
Each evidence card shows its route.

### What the agent gets back

- **Small results come back in full.** For example, up to 50 rows, the same as today.
- **Large results come back as a summary:** row count, time span, distinct values per key column, counts by type, and
  the first and last rows.
- **The agent can always get the full result.** It can ask ExoInsights for more rows, paged or filtered. Or it can read
  the saved file directly and run `jq` or a short script over it.

**The agent can override the limit.** When it needs every row in the chat, it asks for the full result, or sets its own
inline limit for that query. The summary still comes first, so the agent sees the size before the rows. The card notes
the override.

### Choosing the sample rows

The sample rows matter. The agent reads them first, and often reasons from them. A bad sample hides the rows that
explain the issue. So ExoInsights picks them with care, not at random.

**1. Keep the query's own order.** If the KQL sorts or uses `top`, the author chose what matters. The sample takes the
first rows in that order.

**2. With no order in the query, pick by these rules, in this order:**

| Priority | Rows | Why |
| --- | --- | --- |
| 1 | Errors and failures: exceptions, failed dependencies, dead letters, `success == false`, high severity | The issue is usually in a rare row |
| 2 | At least one row of each distinct value in the key columns, such as event name, result code, `AppRoleName` | Rare types must show, not only the common ones |
| 3 | The first and the last rows by time | Shows where the story starts and ends |
| 4 | Rows at the edges of time gaps and bursts | Gaps and bursts are anomalies the skill looks for |
| 5 | Rows near a deploy marker, a new `AppVersion` | Links failures to releases |

**3. Show the sample in time order**, so it reads as a timeline.

**4. Label every sample row with why it was picked**, for example "first", "only `DeadLettered` row", "error", "after gap
of 8 min".

**5. Say what the sample is not.** The summary states that the sample is chosen, not random. The agent must not read
frequencies from it. It uses the counts in the summary for that.

### What is saved

- Every query and every row it returned, in the investigation's local folder, one file per query.
- If a result hits the row cap, the card says so. A partial result never looks complete.
- Saved rows survive log retention, so the report still works later.

### Safety for KQL

- Read only. ExoInsights refuses any command that starts with `.`, the ADX management commands.
- A row cap and a timeout on every query.
- Nothing runs before the pre-flight confirm.

### Compared with today

- **Better:** less context used, the agent can analyse full files with code, every query and its rows are kept as
  proof, and you can see and rerun queries yourself.
- **The risk:** the agent may read only the summary and miss a pattern. The full return for small results and the rich
  summary for large ones guard against this.
- **Fallback:** if ExoInsights is not running, the skill runs `az` directly, as it does today.

## Pairing with the developer's skills

ExoInsights adds a UI to three pieces the developer may already have. It does not replace any of them.

| Piece | What it does | What ExoInsights shows |
| --- | --- | --- |
| An investigation skill | Runs the investigation in seven phases. Queries Log Analytics and App Insights through `az` | The phases, the evidence, the timeline and the report |
| The service MCPs the developer has connected | Reach each service. `get_state` and `read_event_stream` read an aggregate by its ID | Stream and state evidence, with the environment named |
| A stream reading skill | Reads an event stream through the service MCPs, or through a capped Cosmos script as a fallback | Stream reads, with their scope, cap and completeness |

### The seven phases on the page

| Phase in the skill | On the page |
| --- | --- |
| 1. Gather parameters | A case header: stream ID, service, environment, time range. The agent fills it. You can edit it |
| Pre-flight confirmation | A confirm card with the scope. Nothing runs until you confirm, on the page or in the chat |
| 3. Query data | One evidence card per query: route, workspace, KQL, time range, row count, saved rows |
| 4. Build timeline | The main view: one lane per service, plus a lane for the event stream. The dead-lettered message sits at its `OccurredAt` |
| 5. Anomalies | Findings, one per anomaly type: ID mismatch, missing event, ACL gap, time gap, duplicate account |
| 6. Present findings | The live report, in the skill's own sections: Summary, Root cause, Timeline, Evidence, Impact, Resolution, Queries used |
| 7. Next steps | Follow-ups: update the ADO work item, save to `docs/investigations/`. Both need your confirm |

### Evidence strength

The skills say a log line is a claim, and the event stream is truth. So each piece of evidence shows its strength.

| Strength | Source | Look |
| --- | --- | --- |
| Claim | A log line only | Marked "log only". A finding that rests only on claims says so |
| Confirmed | An event in the stream, from `read_event_stream` | Marked "in the stream" |
| Service-computed | A `summary` value from `get_state` | Quoted as returned. The page never derives a new number from it, least of all money |

**A missing log line is not proof.** The telemetry pipeline drops most traces. So a "missing event" finding based on
logs alone shows as weak. A gap in the event numbers of the stream shows as strong.

### Rules from the skills that the page enforces

- **Environment on every card.** Each piece of evidence names the gateway environment or workspace it came from. A mix of
  staging and production in one investigation is flagged.
- **Denominator next to every failure count.** A failure chart shows attempts and successes beside failures, per day. A
  count without a denominator is flagged.
- **App Insights offset check.** An App Insights query whose `--offset` is shorter than its `ago()` gets a warning.
- **Widening ladder.** The time range chip shows the rung: 24 hours, then 7 days, then a question card.
- **Stream completeness.** A stream read shows events retrieved and whether it reached the end. A partial read never
  looks complete.
- **Personal data off by default.** Redacted values show as `[redacted]`. Asking for personal data is a human action with
  a reason, and the card notes it is audit-logged.
- **Throttling stops the read.** A 429 on a Cosmos read shows as a stop, with a question. No retry loop.

### New views this makes possible

- **Point in time.** `get_state` takes `upToEventNumber`. A slider along the stream lane shows the aggregate state after
  any event. You see the state when the failing message arrived.
- **Long streams stay out of the chat.** The skill already writes long streams to a dump file through a sub-agent.
  ExoInsights reads that file and shows it. The chat gets the summary, the page gets the events.
- **Deploy markers.** The skill's version query finds when a new `AppVersion` first appeared. Those show as markers on
  the timeline. Later, ExoRelease could supply them.

## The live report

The report is not a final step. It is built during the session, as you dig. The report is the set of findings you
choose to keep.

- You and the agent add findings to the report as they come up.
- You remove findings that turn out to be noise.
- You reorder findings so the story reads well.
- The agent adds an explanation to each finding: what the evidence shows and why it matters.
- The agent sends key chat content to ExoInsights. The server cannot see the chat, so anything not sent is not in the
  report.

**Export.** When you are done, export the report as a document. Each finding shows its statement, chart, result table
and query. Threads can go in as an appendix. Anyone who reads it can rerun every query, so the report is checkable.

**Default content.** Confirmed findings go in. Open and rejected findings go in only if you choose.

## Charts and shared context

The agent can show a query result as a chart. Chart types to start: time chart, bar, pie, table and single number. KQL
already has a `render` operator, for example `| render timechart`, so the tool can read the chart type from the query.

The chart is shared context in both directions:

- **Agent to you.** The agent builds panels while it investigates. You watch it work.
- **You to the agent.** You drag over a spike. That time range goes to the agent as context.
- **Drill down.** You click a bar, for example one service or one error type. The agent digs into it.
- **Notes on points.** Both of you can pin a note on a chart point, like "deploy here" or "first error".

**Chart library.** Apache ECharts. It has many chart types and good brush (drag to select) support.

## Investigation templates

Each investigation type gets a starting layout. The agent and you build from there.

| Type | Starts with |
| --- | --- |
| System-wide issue | A timeline, error rates per service, recent deploys |
| Individual case | One crew member or booking, and its events in time order |
| Traffic analysis | Volumes and trends over time |

## Safety and customer data

- **Read only.** ExoInsights never writes to a service or a data store.
- **Block ADX management commands.** These start with a dot, for example `.drop table`. Refuse any query that starts with
  `.`.
- **Limit queries.** Every query gets a row limit and a timeout.
- **Redact before export.** Logs and case records can hold customer data, like phone numbers. Run a redact step before a
  report leaves the machine. Individual case investigations need this most.
- **Local storage only.** Saved investigations stay on the developer's machine, never in the repo.

## Open questions

- [ ] Where does the service to log store map come from: the shared workbook, or a config copy?
- [ ] Should ADX query App Insights through its proxy cluster, to give one entry point?
- [ ] What export format does the report need: Markdown, HTML or Word?
- [ ] How should redaction work: fixed rules, or the agent marks fields and you approve?
- [ ] Is the shared library with ExoBranch worth building first?
- [ ] Add ADX as a third route in the investigation skill. Newer and updated services log to ADX, and the skill predates
  that move. Should each service's `service-info` resource decide the route?
- [ ] Should cross-service investigations from the skill's step 3B show as one timeline or one lane per service?
