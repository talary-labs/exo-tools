# exocode-feedback-watch Specification

## Purpose
Lets the agent keep chatting with the developer while a review is open: the agent runs `exocode watch` in the background, and it ends as soon as the developer has sent comments or finished, so the agent collects them at once.

## Requirements

### Requirement: Background wait for feedback

The `exocode watch` command SHALL wait until the developer sends comments or finishes a review, then prints one short line saying what is waiting and ends. The command SHALL NOT take the feedback itself: the agent still collects it with `wait_for_feedback`, so feedback is delivered in exactly one place.

#### Scenario: Developer sends comments

- **GIVEN** the watch command is running for a review
- **WHEN** the developer sends 2 comments from the page
- **THEN** the command prints that 2 comments are waiting, names the review, and ends with success within 2 seconds
- **AND** the comments are still waiting to be collected by the agent

#### Scenario: Developer finishes

- **GIVEN** the watch command is running for a review
- **WHEN** the developer finishes the review with no drafts
- **THEN** the command prints that the developer finished the review and ends with success

#### Scenario: Feedback already waiting

- **GIVEN** the developer sent comments that the agent has not collected
- **WHEN** the watch command starts
- **THEN** it ends at once and says the comments are waiting

#### Scenario: Server stops

- **GIVEN** the watch command is running
- **WHEN** the ExoCode server stops
- **THEN** the command prints that ExoCode is not running and ends with a failure exit code

#### Scenario: Run inside the repo

- **GIVEN** a review is open for the repo in the current folder
- **WHEN** the developer or the agent runs the watch command with no arguments
- **THEN** it finds the running review for the current branch on its own

#### Scenario: No review open

- **WHEN** the watch command runs in a repo with no open review
- **THEN** it says no review is open and ends with a failure exit code

### Requirement: Only the local user can find the server

The details the watch command uses to find and reach a running review SHALL be readable only by the current user, and SHALL be removed when the server stops.

#### Scenario: Server stops cleanly

- **GIVEN** a running server that wrote its connection details
- **WHEN** the server stops
- **THEN** the connection details are removed

#### Scenario: Stale details

- **GIVEN** connection details left by a server that crashed
- **WHEN** the watch command reads them
- **THEN** it sees that the server is gone and says ExoCode is not running

### Requirement: The watch command runs the same build

The command the agent gets for watching a review SHALL start the same build of the tool that serves the review, whether the tool is installed or run from the package cache.

#### Scenario: Run from the package cache

- **GIVEN** Claude Code started the tool from the team's NuGet feed, without a global install
- **WHEN** the agent opens a review
- **THEN** the watch command it gets starts that same build, and works without `exocode` on the path

#### Scenario: Installed tool

- **GIVEN** the tool is installed as `exocode`
- **WHEN** the agent opens a review
- **THEN** the watch command it gets starts `exocode`
