# exoinvestigate-findings Specification

## Purpose
Make every conclusion of an investigation a statement with its proof attached, so weak claims show at once and only
the engineer decides what is true.

## Requirements

### Requirement: A finding is one statement with its proof

A finding SHALL hold one short statement in plain words, the evidence that proves it, its author, its status (open,
confirmed, rejected or inconclusive), and, when the agent gives them, the anomaly it names and an explanation of what
the evidence shows and why it matters. It SHALL be able to belong to a case.

#### Scenario: The agent adds a finding

- **WHEN** the agent adds "The customs callback arrived after the booking had moved to Closed at event #41" with a stream read as its evidence
- **THEN** the finding shows as Open, "in the stream", with a link to that evidence

### Requirement: No claim without proof

A finding with no evidence SHALL show as unbacked. A finding that rests only on log lines SHALL show as "log only" and
say why that is weak: the telemetry pipeline drops most traces, so a missing log line proves nothing. A finding with a
stream read SHALL show as "in the stream".

#### Scenario: Unbacked

- **WHEN** the agent adds "The v2.14.0 deploy caused the failures" with no evidence
- **THEN** the finding shows a red "unbacked" chip

#### Scenario: Weak proof

- **WHEN** a finding about a time gap rests only on a KQL result
- **THEN** it shows "log only" and says that a missing log line is weak proof

### Requirement: Only the engineer confirms or rejects

Only the engineer SHALL confirm or reject a finding, on the page. The agent SHALL be able to add and change findings,
mark one inconclusive or open, and ask the engineer to decide; it SHALL be refused when it tries to confirm or reject.
When the agent changes the statement or adds new evidence to a finding the engineer already decided, the finding SHALL
open again, because the engineer decided on other words. The agent SHALL NOT change a status the engineer set. The
agent SHALL be told of every decision the engineer makes.

#### Scenario: The agent tries to confirm

- **WHEN** the agent sets a finding to confirmed
- **THEN** it is refused and told that only the developer confirms or rejects a finding

#### Scenario: Ready for the engineer

- **WHEN** the agent asks the engineer to decide a finding
- **THEN** the finding shows "The agent asks you to decide" with Confirm, Reject and Inconclusive, and the investigation needs the engineer

#### Scenario: The agent tries to undo a rejection

- **GIVEN** the engineer rejected a finding
- **WHEN** the agent sets it to open
- **THEN** it is refused and told to say what it found in a thread on the finding

#### Scenario: Changed after a decision

- **GIVEN** the engineer confirmed a finding
- **WHEN** the agent changes its statement
- **THEN** the finding is open again

### Requirement: Rejected and inconclusive findings stay

A rejected finding SHALL stay, struck through, to show what was ruled out. Inconclusive SHALL be a result in its own
right, for a finding whose evidence is not enough to confirm or reject it.

#### Scenario: Ruled out

- **WHEN** the engineer rejects a finding
- **THEN** it stays in the list, struck through, under Rejected in the tree

### Requirement: The engineer makes findings too

The engineer SHALL be able to write a finding about a range they dragged on a chart. The finding SHALL link that
evidence, and the agent SHALL be told to look into it and add the evidence that backs or rejects it.

#### Scenario: From a spike

- **GIVEN** the engineer dragged over 10:00 to 12:00 on a chart
- **WHEN** they add the finding "Failures start at the deploy"
- **THEN** the finding shows "by you" with that chart as evidence, and the agent is told to look into it
