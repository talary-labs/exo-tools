# exoinvestigate-evidence: design notes

- Queries go over the stores' query APIs with a bearer token from `az account get-access-token --resource <api>`
  (`AzCliTokens` in the platform): Log Analytics `POST https://api.loganalytics.io/v1/workspaces/<id>/query`, App
  Insights `POST https://api.applicationinsights.io/v1/apps/<appId>/query` (the app id is read once from the
  component's ARM resource; a subscription name is turned into its id from the ARM subscription list), ADX
  `POST <cluster>/v1/rest/query` with `servertimeout` 2 minutes. A 401 is retried once with a new token; a 429 is not.
- `KqlQuery.Prepare`: refuses an empty query and any statement (split on `;` and new lines, comments removed) that
  starts with `.`; reads `| render <visual>` into a chart kind and leaves it out of the query; finds the widest
  `ago()`; appends `| take <cap + 1>` so a capped result is known. Default cap 10,000, at most 50,000; client timeout
  120 seconds.
- Timespan sent to Log Analytics and App Insights: the scope's interval at rung 3; otherwise the widest literal `ago()`
  (or the rung's range) plus one hour. Below rung 3 a query with `datetime()`, `now(<value>)`, `ago(<variable>)` or a
  time filter without a literal `ago()` is refused (`ask-for-window`). ADX gets no timespan and is refused without a
  time filter.
- The scope has a version that goes up on every `set_scope`; a confirm (page or chat) names the version it is for.
  A query's target must equal the scope's confirmed target, except for the engineer's own rerun.
- A Log Analytics or App Insights answer with rows and an `error` (such as `PartialError`), or an ADX status row of
  severity 0 to 2 saying a limit was exceeded, marks the result partial: capped, with a warning. Any failure while
  running or saving marks the evidence failed; answers in an unexpected shape become a failure with the store named.
- Saved rows: `{"columns": [{"name", "type"}], "rows": [[...]]}`, written atomically. Stream reads become columns
  `eventNumber`, `eventType`, `occurredAt`, `body`; the number, type and time are found by their usual names
  (`eventNumber`/`number`, `eventType`/`type`, `occurredAt`/`OccurredAt`/`at`, also inside the body).
- Sampling (`Sampling.Sample`): 20 rows; errors take up to half, spread over time; key columns are the usual names
  (`Name`, `ResultCode`, `AppRoleName`, `cloud_RoleName`, `AppVersion`, ...) plus text columns with 2 to 12 values that
  are not GUIDs; gaps are deltas above 5 times the median and at least a minute (3 largest); bursts are minutes with at
  least 5 times the median and 10 rows (3 largest). The note sent with every sample is `Sampling.SampleNote`.
- Inline limit 50 rows, the agent may ask for up to 5,000 (`returnRows`).
- Saved queries are kept across investigations in the state, keyed by service, compared without case.
