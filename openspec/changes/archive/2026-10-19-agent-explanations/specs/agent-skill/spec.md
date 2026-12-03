## ADDED Requirements

### Requirement: The skill tells the agent how to explain code

The skill SHALL tell the agent to explain code with an explanation whenever it describes or walks through code in a repo with a review open, as often as that helps, instead of explaining at length in the chat. It SHALL say how to give the title, summary and steps, to point at a single place with a pointer, to name lines as plain text when a page is open and as links when none is, and to mention each explanation in one chat line.

#### Scenario: Developer asks how a feature works

- **GIVEN** a review of the repo is open in BranchView
- **WHEN** the developer asks the agent how retries work
- **THEN** the skill tells the agent to explain it with an explanation of steps on the code
- **AND** to write one short line in the chat naming the explanation

#### Scenario: Naming lines with a page open

- **GIVEN** the review page is open
- **WHEN** the agent names lines in the chat
- **THEN** the skill tells it to write plain `path:start-end` text with no link
