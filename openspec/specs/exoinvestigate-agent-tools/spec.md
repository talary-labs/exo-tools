# exoinvestigate-agent-tools Specification

## Purpose
Give the agent what it needs to run an investigation through ExoInvestigate while the investigation skill stays the method,
and keep the plain terminal path working when ExoInvestigate is not there.

## Requirements

### Requirement: The investigation tools

ExoInvestigate SHALL give the agent, beside the loop tools every Exo tool has: open an investigation; state, confirm (with
the engineer's words) and widen the scope; run a query; get more rows; send a service result as evidence; add and
change cases; add and change findings; write the overview; move the phase; mark the timeline; set a chart; write a
report section; save a query for the service; propose next steps and mark them done; and read where the investigation
is. Every tool SHALL take a call that leaves out its optional values.

#### Scenario: The tool list

- **WHEN** the agent lists the tools of ExoInvestigate
- **THEN** it gets the five loop tools and the investigation tools

#### Scenario: Optional values left out

- **WHEN** the agent opens an investigation with only a title and a kind
- **THEN** it opens, without asking for the values the agent left out

### Requirement: The agent reads the loop and the rules first

The tool SHALL tell the agent, when it connects, the loop and the rules: open, state the scope and wait for the
engineer's confirm, run queries and send service results as evidence, link evidence to every finding, read frequencies
from the counts and not from the sample, widen only to 7 days alone, only the engineer confirms findings, and next steps
that change things wait for the engineer.

#### Scenario: Connecting

- **WHEN** the agent connects to ExoInvestigate
- **THEN** its instructions include "No claim without proof"

### Requirement: The agent hears what the engineer did

The agent SHALL be told, through its wait for feedback and grouped by investigation, when the engineer confirms the
scope, adds a finding, decides a finding, runs a query again, finishes, or confirms a next step, besides the engineer's
comments. A background watch command SHALL end when something waits for the agent, as in every Exo tool.

#### Scenario: The engineer confirms the scope

- **GIVEN** the agent waits for feedback
- **WHEN** the engineer presses Confirm scope
- **THEN** the wait returns a notice under the investigation's header saying the agent may run queries now

### Requirement: The investigation skill stays the method

The investigation skill SHALL say, in a short section, how its steps map to ExoInvestigate when its tools are there, and
SHALL keep its plain `az` path for when they are not. It SHALL also have a route for ADX, used when a service's own
`service-info` names a cluster.

#### Scenario: ExoInvestigate is not installed

- **WHEN** the engineer asks to investigate and no ExoInvestigate tools are there
- **THEN** the agent runs the investigation with `az` as before
