# exoinvestigate-timeline-and-charts Specification

## Purpose
Show the investigation's story in time, and let a chart carry context both ways: the agent shows what it found, the
engineer points at what they see.

## Requirements

### Requirement: One timeline from every read

The timeline SHALL hold one lane per service, built from the rows of every query that has a time column, and one lane
for each event stream the agent read. Rows that summarise many events SHALL not be drawn as points. Errors SHALL show
in red. The dead-lettered message and other points the agent marks SHALL show as markers at their time, and a deploy
SHALL show as a marker where a new version of the service first appears. When there are more lanes than can be read
side by side, the timeline SHALL draw the service under investigation and those with the most errors, and SHALL say
how many it left out.

#### Scenario: Lanes from a query

- **WHEN** the agent runs a query of exceptions with their service and time
- **THEN** the timeline shows a lane per service with each exception in red

#### Scenario: The dead letter

- **WHEN** the agent marks the dead-lettered message at its OccurredAt
- **THEN** a red line with "Dead-lettered" and the time crosses the timeline there

#### Scenario: Too many services

- **WHEN** the reads touch 73 services
- **THEN** the timeline draws 12 and says "61 more services not drawn: the ones with fewest errors"

### Requirement: The account at any event

On a stream lane, the engineer SHALL be able to pick any event. A side panel SHALL show the account's state after that
event as the service computed it, quoted and never recalculated. When no state was read at that event, the panel SHALL
show the nearest earlier one and offer to ask the agent for the state at that event.

#### Scenario: State at event 17

- **GIVEN** the agent read the state up to event 17
- **WHEN** the engineer picks event 17 on the stream lane
- **THEN** the panel reads "Account at event #17" with each value as the service returned it

#### Scenario: No state read there

- **WHEN** the engineer picks an event with no state read
- **THEN** the panel offers "Ask the agent for the state at #<event>", which starts a thread draft saying so

### Requirement: Charts from the query

A query result SHALL show as a time chart, bar, pie, table or single number. The chart SHALL be read from the query's
`render`, or set by the agent. Colours SHALL come from the page's theme, with failures in red. A time chart SHALL show
the deploys of the service under investigation.

#### Scenario: render timechart

- **WHEN** the agent runs a query ending in "| render timechart"
- **THEN** its card draws a time chart, and the query sent to the store has no render

### Requirement: The engineer points at a chart

The engineer SHALL be able to drag over a time range of a chart. The range SHALL go to the agent as what the engineer
points at, and the page SHALL offer to start a thread on it or to write a finding about it.

#### Scenario: Dragging over a spike

- **WHEN** the engineer drags over 10:00 to 12:00 UTC on a chart
- **THEN** the page shows "Selected <chart>, 10:00 to 12:00 UTC", and the agent reading what the engineer points at gets that range
