# exoinvestigate-evidence Specification

## Purpose
Keep every read of an investigation as proof that still shows in six months, run KQL safely on the engineer's own
sign-in, and give the agent results it can reason from without filling the chat.

## Requirements

### Requirement: ExoInvestigate runs read-only KQL itself

ExoInvestigate SHALL run KQL on Log Analytics, App Insights and ADX with the engineer's Azure CLI sign-in, and SHALL only
read. It SHALL refuse any query with a command that starts with a dot, even after comments or let statements. It SHALL
cap every result's rows and time out every query. When the store says too many requests, ExoInvestigate SHALL stop that
read, show it as stopped and not retry.

#### Scenario: A management command

- **WHEN** the agent asks to run ".drop table AppEvents"
- **THEN** it is refused because ExoInvestigate only reads, and nothing is sent

#### Scenario: Throttled

- **WHEN** the store answers a query with too many requests
- **THEN** the evidence card shows Stopped and the agent is told to ask the engineer when to run it again

#### Scenario: Not signed in

- **WHEN** the engineer has not signed in to the Azure CLI
- **THEN** the query fails with "Run az login to read telemetry."

### Requirement: The store's time window never clips the query

When ExoInvestigate runs a query on a store that applies its own time window, it SHALL set that window from the query: a
little wider than the query's own `ago()`, or the range the engineer chose. A query with no time filter SHALL be bounded
by the scope's range and its card SHALL say so. An ADX query SHALL need a time filter, because ADX has no window of its
own. A query that names dates outside the range the engineer chose SHALL say so on its card.

#### Scenario: A 45-day query on App Insights

- **GIVEN** the engineer chose a 45-day range
- **WHEN** the agent runs a query that reads ago(45d) on App Insights
- **THEN** the store reads the 45 days, not the last hour

#### Scenario: Fixed dates

- **GIVEN** the engineer chose 2026-03-18 10:00 to 14:00 UTC
- **WHEN** the agent runs a query on datetime(2026-03-18T10:00:00Z) to datetime(2026-03-18T14:00:00Z)
- **THEN** the store reads that window, not the last day

#### Scenario: ADX without a time filter

- **WHEN** the agent runs an ADX query with no time filter
- **THEN** it is refused and told to add one

### Requirement: Every row is saved, and a partial result never looks complete

Every query SHALL save every row it returned in the investigation's folder, so the evidence survives log retention.
Each card SHALL show the route, the store, the environment, the query, the row count, the time it was read, and how
strong the evidence is. A result that hit the row cap SHALL say "capped" and that more rows exist. A result the store
cut short, such as at its size limit, SHALL say that only part came back. A query that fails in any way SHALL show as
failed with why, never as still running.

#### Scenario: Hitting the cap

- **WHEN** a query returns more rows than its cap of 10,000
- **THEN** the card says "capped at 10,000, more exist" and the agent is told to narrow the query or raise the cap

#### Scenario: Opening the rows

- **WHEN** the engineer opens the rows of a card
- **THEN** every saved row shows, a page at a time, with a filter, and the file it is saved in

### Requirement: What the agent gets back

A small result SHALL come back to the agent in full (up to 50 rows). A larger one SHALL come back as a summary (the
row count, whether it was capped, the time span, the counts of each value in the key columns, and the first and last
rows) and a sample of chosen rows. The agent SHALL be able to get more rows, paged or filtered, or read the saved file.
The agent SHALL be able to ask for more rows in full for one query, and the card SHALL note it.

#### Scenario: A large result

- **WHEN** a query returns 1,583 exception rows
- **THEN** the agent gets the counts by service and exception type, the first and last rows, and up to 20 chosen rows with why each was picked

### Requirement: The sample is chosen with care, not at random

When the query sets its own order, the sample SHALL be its first rows. Otherwise the sample SHALL take, in this
order: errors and failures; one row of each value of the key columns, rare ones first; the first and last rows by
time; the rows at the edges of time gaps and the start of bursts; the first row of each new version. It SHALL be shown
in time order, every row labelled with why it was picked, and the summary SHALL say that the sample is chosen, so the
agent reads frequencies from the counts.

#### Scenario: A rare event

- **GIVEN** 196 events of which one is ExpirationProcessorCompleted
- **WHEN** the agent gets the sample
- **THEN** that row is in it, labelled "only ExpirationProcessorCompleted row"

#### Scenario: A gap

- **WHEN** events stop for 8 minutes
- **THEN** the rows on either side are in the sample, labelled "before a gap of 8 min" and "after a gap of 8 min"

### Requirement: Service MCP results are evidence too

The agent SHALL send ExoInvestigate the results of service MCP calls it made through the gateway: a stream read, a state
read, or any other record. A long stream SHALL come as the dump file the agent wrote, and ExoInvestigate SHALL keep a copy.
Every such card SHALL name the environment the gateway named. A stream read SHALL show how many events came back and
whether it reached the end; missing event numbers SHALL be flagged. Asking for personal data SHALL need the engineer's
reason, and the card SHALL say it was audit-logged.

#### Scenario: A partial stream

- **WHEN** the agent sends a stream read that did not reach the end
- **THEN** the card says "did not reach the end" and warns that events may be missing

#### Scenario: A gap in the stream

- **WHEN** a stream read holds events 1, 2 and 5
- **THEN** the card warns that events 3 and 4 are missing

### Requirement: Evidence strength

Each piece of evidence SHALL show its strength: a KQL result is "log only", a stream read is "in the stream", and a
state or other service result is "from the service". A state result SHALL be quoted as the service returned it; the
page SHALL never derive a new number from it.

#### Scenario: A state read

- **WHEN** the agent sends a get_state result with a summary
- **THEN** the card lists each summary value as returned, marked "from the service"

### Requirement: The skills' rules on every card

A card SHALL warn when its query has no time filter, when it uses `has` (which matches whole words only), and when a
chart counts failures without the attempts or successes beside them. The investigation SHALL warn when its evidence
mixes environments.

#### Scenario: No denominator

- **WHEN** a time chart shows only failed requests
- **THEN** the card warns that a failure count means nothing alone, and asks for the attempts and successes per day

#### Scenario: Mixed environments

- **WHEN** one card came from staging and another from production
- **THEN** the investigation shows a warning naming both

### Requirement: The engineer can rerun and keep queries

The engineer SHALL be able to run a KQL query again from its card; the new result SHALL be a new card, and the agent
SHALL be told how the row count changed. The engineer or the agent SHALL be able to save a query against the service,
and the next investigation of that service SHALL offer it first, in any Claude session.

#### Scenario: Saved for the service

- **GIVEN** a query was saved for Contoso.Crews.Boarding
- **WHEN** a new investigation states that service in its scope
- **THEN** the agent gets the saved query back, and the overview lists it

#### Scenario: Saved in another session

- **GIVEN** a query was saved for Contoso.Crews.Boarding in another Claude session
- **WHEN** this session's investigation states that service in its scope
- **THEN** the agent gets that saved query back
