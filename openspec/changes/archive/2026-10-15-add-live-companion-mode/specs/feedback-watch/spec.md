## ADDED Requirements

### Requirement: Background wait for feedback

The tool SHALL provide a command that waits until the developer sends comments or approves a review, then prints one short line saying what is waiting and ends. The command SHALL NOT take the feedback itself: the agent still collects it with the existing wait for feedback tool, so feedback is delivered in exactly one place.

#### Scenario: Developer sends comments

- **GIVEN** the watch command is running for a review
- **WHEN** the developer sends 2 comments from the page
- **THEN** the command prints that 2 comments are waiting, names the review, and ends with success within 2 seconds
- **AND** the comments are still waiting to be collected by the agent

#### Scenario: Developer approves

- **GIVEN** the watch command is running for a review
- **WHEN** the developer approves the review
- **THEN** the command prints that the review is approved and ends with success

#### Scenario: Feedback already waiting

- **GIVEN** the developer sent comments that the agent has not collected
- **WHEN** the watch command starts
- **THEN** it ends at once and says the comments are waiting

#### Scenario: Server stops

- **GIVEN** the watch command is running
- **WHEN** the BranchView server stops
- **THEN** the command prints that BranchView is not running and ends with a failure exit code

#### Scenario: Run inside the repo

- **GIVEN** a review is open for the repo in the current folder
- **WHEN** the developer or the agent runs the watch command with no arguments
- **THEN** it finds the running review for the current branch on its own

#### Scenario: No review open

- **WHEN** the watch command runs in a repo with no open review
- **THEN** it says no review is open and ends with a failure exit code

### Requirement: Only the local user can find the server

The details the watch command uses to reach the server SHALL be readable only by the current user and SHALL be removed when the server stops.

#### Scenario: Server stops cleanly

- **GIVEN** a running server that wrote its connection details
- **WHEN** the server stops
- **THEN** the connection details are removed

#### Scenario: Stale details

- **GIVEN** connection details left by a server that crashed
- **WHEN** the watch command reads them
- **THEN** it detects that the server is gone and says BranchView is not running
