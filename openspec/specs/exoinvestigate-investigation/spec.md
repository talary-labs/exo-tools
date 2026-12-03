# exoinvestigate-investigation Specification

## Purpose
Give an investigation a shared place beside the chat: the engineer and the agent see the same scope, cases, findings
and evidence, and nothing is read before the engineer agrees what will be read.

## Requirements

### Requirement: An investigation is a context of the session

The agent SHALL open an investigation with a title, its kind (individual case, system-wide issue or traffic analysis)
and where it started, such as a support request. The investigation SHALL be a context of the session, with its own
folder on the engineer's machine for its saved rows and its report. Every message to the agent about it SHALL start
with a header that names the investigation, its folder, its environment, its service and its ID. One session SHALL
hold several investigations, and an investigation SHALL be opened again in a later session.

#### Scenario: Opening an investigation

- **WHEN** the agent opens "Dead-lettered customs callback on a cargo booking" as an individual case started from support request 4812
- **THEN** the page opens on it, and the header reads "Investigation · Individual case" with the title and "Started from support request 4812"

#### Scenario: Header of every message

- **GIVEN** the scope names staging, the service Contoso.Crews.Boarding and an ID
- **WHEN** the engineer sends a comment on a finding
- **THEN** the agent receives it under "investigation: <title> · path: <folder> · environment: stg · service: Contoso.Crews.Boarding · id: <ID>"

#### Scenario: Resumed in a new session

- **GIVEN** an investigation was left with evidence and findings
- **WHEN** a new session opens it by its id
- **THEN** every piece of evidence, finding, case and thread is there

### Requirement: Nothing runs before the pre-flight confirm

The agent SHALL state the scope: the environment, the service, the ID, related IDs, the time range and where queries
run. The page SHALL show it as a pre-flight card, and SHALL run no query until the engineer confirms it, on the page or
in the chat. When the engineer confirms in the chat, the agent SHALL record the engineer's own words, and the card
SHALL show them. Changing the scope SHALL ask for the confirm again, and a confirm given for a scope that changed
since it was shown SHALL be refused. A query on another store than the one confirmed SHALL need a new confirm.

#### Scenario: A query before the confirm

- **GIVEN** the scope waits for the engineer
- **WHEN** the agent asks to run a query
- **THEN** it is refused and told to ask the engineer to confirm the scope

#### Scenario: Confirmed on the page

- **WHEN** the engineer presses Confirm scope
- **THEN** the card shows "Pre-flight confirmed" with the time, and the agent is told it may run queries now

#### Scenario: Confirmed in the chat

- **WHEN** the engineer writes "yes, go ahead" in the chat and the agent records it
- **THEN** the card shows that it was confirmed in the chat, with those words

#### Scenario: The scope changes

- **GIVEN** the scope was confirmed
- **WHEN** the agent changes the environment
- **THEN** the card asks for the confirm again and no query runs until then

#### Scenario: Confirming a scope that changed

- **GIVEN** the page shows the scope for staging
- **WHEN** the agent changes it to production and the engineer then presses Confirm scope on the old card
- **THEN** the confirm is refused and the engineer is asked to read the scope again

#### Scenario: Another store

- **GIVEN** the engineer confirmed queries on the staging Log Analytics workspace
- **WHEN** the agent asks to run a query on a production App Insights instance
- **THEN** it is refused and told to state the new store and ask the engineer

### Requirement: The widening ladder

The time range SHALL start at the last 24 hours. It SHALL widen to 7 days on its own after an empty result, and the
header SHALL show the rung, such as "Last 24 h · rung 1 of 3". A wider range SHALL be the engineer's choice: a query
or a request reaching beyond 7 days SHALL be refused with the question to ask. Below a range the engineer chose, a
query whose time range cannot be read from it (fixed dates, `now()` with a value, `ago()` of a variable) SHALL be
refused, so the ladder is never climbed without the engineer. A range that starts before the stores'
90-day retention SHALL say that the logs are gone.

#### Scenario: Widening to 7 days

- **WHEN** the agent widens after an empty 24-hour result, or runs a query that reads 3 days
- **THEN** the range becomes 7 days and the evidence card says it widened

#### Scenario: A range that cannot be read

- **WHEN** the agent runs a query that reads `ago(lookback)` with lookback set to 30 days
- **THEN** it is refused and told to use a literal `ago()` or ask the engineer for the window

#### Scenario: Wider than 7 days

- **WHEN** the agent runs a query that reads 30 days without the engineer choosing that range
- **THEN** it is refused and told to ask the engineer whether to go wider, or to check the ID and the service first

### Requirement: Cases carry their IDs

A case SHALL be one crew member, booking or account the investigation looks at, with every ID that reaches it. Each ID SHALL
show with a copy button. The first case SHALL be marked as the one the investigation started with. A case found by the
agent SHALL say so and how it was found. Queries filed under a case SHALL show the case's IDs marked in the query.

#### Scenario: Copying an ID

- **WHEN** the engineer presses the copy button beside "CrewId cr-c5e113"
- **THEN** "cr-c5e113" is on the clipboard

#### Scenario: A new case from a thread

- **GIVEN** the engineer pasted one ID in a thread
- **WHEN** the agent finds the other IDs and adds the case
- **THEN** the tree lists the case with "Found by the agent" and each ID

### Requirement: One layout, a tree and one content column

The Investigation tab SHALL show the investigation's header, a bar of the investigation skill's seven phases with the
current one marked, a tree on the left and one content column. The tree SHALL hold Overview, Cases, Timeline,
Findings (by status), Evidence (by route) and Account state, with a count beside each and a red badge where something
waits for the engineer. The tabs SHALL be Session, Investigation, Report and Conversation, with Finish investigation
at the right of the tab bar.

#### Scenario: The overview

- **WHEN** the engineer opens the Investigation tab
- **THEN** the content column shows the pre-flight card, "Where we are" as the agent last wrote it, the newest chart and every finding

#### Scenario: Something waits

- **GIVEN** the agent asks the engineer to decide one finding
- **WHEN** the engineer looks at the tree
- **THEN** Findings shows a red badge with 1

### Requirement: The Session tab says which investigation needs the engineer

Each investigation SHALL map to one of the four levels. It needs the engineer while the scope waits for the confirm,
a finding waits for the engineer's decision, a next step waits for a confirm or the agent asked something. It is in
progress while it runs, and done once finished.

#### Scenario: A finding waits

- **GIVEN** the agent marked a finding ready for the engineer
- **WHEN** the engineer opens the Session tab
- **THEN** the investigation's card shows "Needs you" and "1 finding waits for your decision"
