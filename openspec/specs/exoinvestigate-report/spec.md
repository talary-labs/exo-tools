# exoinvestigate-report Specification

## Purpose
Build the report while the investigation runs, from the findings the engineer keeps, so that finishing is a choice and
not a writing task, and the report can be checked by anyone who reads it.

## Requirements

### Requirement: The report is live

The Report tab SHALL show the report as it stands, in the investigation skill's sections: Summary, Root cause, the
findings in the report as the evidence, Impact and Resolution. The agent SHALL write the sections; the engineer SHALL be
able to edit them. A confirmed finding SHALL join the report. The engineer SHALL be able to add or remove any finding
and change the order the findings read in.

#### Scenario: A confirmed finding joins

- **WHEN** the engineer confirms a finding
- **THEN** it is the next numbered finding in the report

#### Scenario: Reordering

- **WHEN** the engineer moves the third finding up
- **THEN** it becomes the second, in the page and in the export

#### Scenario: The agent writes the summary

- **WHEN** the agent writes the summary
- **THEN** the Summary section shows it, with Edit for the engineer

### Requirement: Finishing saves the report on this machine

Finish investigation SHALL ask for the outcome: root cause found, or inconclusive. It SHALL write the report as
Markdown in the investigation's folder, never in a repo. The export SHALL hold the confirmed findings in the report;
open, inconclusive and rejected ones only when the engineer chooses, rejected ones under "Ruled out". Threads SHALL go
in as an appendix only when the engineer chooses.

#### Scenario: Finishing

- **WHEN** the engineer finishes with "Root cause found"
- **THEN** the report is saved in the investigation's folder, the page shows where, and the agent is told to propose the next steps

#### Scenario: Inconclusive

- **WHEN** the evidence is not enough and the engineer finishes as inconclusive
- **THEN** the report's outcome reads "Inconclusive"

#### Scenario: An open finding

- **GIVEN** an inconclusive finding is in the report
- **WHEN** the engineer finishes without choosing to include unconfirmed findings
- **THEN** the export leaves it out

### Requirement: The export can be checked

Each finding in the export SHALL show its status, its strength and its evidence with route, environment, row count and
where its rows are saved. Every query behind the findings SHALL be in "Queries used", so anyone can run it again.

#### Scenario: Running a query again from the report

- **WHEN** a reader opens "Queries used"
- **THEN** each query is there in full with the store it ran on and its time window

### Requirement: The export is redacted

Before the report is written or previewed, a redact step SHALL replace emails, phone numbers, national ID numbers
and card numbers with "[redacted]". The report SHALL say how many values it replaced and that names are not found.

#### Scenario: A phone number in a finding

- **WHEN** a finding says "Customer +447700900123 got a callback after close"
- **THEN** the exported report reads "Customer [redacted] got a callback after close"

#### Scenario: Preview

- **WHEN** the engineer presses Preview the export
- **THEN** the page shows the report exactly as it would be written, already redacted

### Requirement: Next steps wait for the engineer

After finishing, the agent SHALL propose next steps, such as updating the work item or saving the report to the repo's
`docs/investigations/`. A step that changes things SHALL wait for the engineer's confirm on the page; the agent SHALL be
refused when it marks such a step done before. The engineer SHALL be able to add and remove steps, and reopen the
investigation.

#### Scenario: Updating the work item

- **GIVEN** the agent proposed "Add the findings to work item 123456", which changes things
- **WHEN** the agent marks it done before the engineer confirmed it
- **THEN** it is refused and told to ask the engineer
