# Spec Delta

## Purpose

Tells an AI agent how to run a BranchView review loop correctly, so it opens the review, waits for the developer, answers every comment, and stops only when the developer approves.

## ADDED Requirements

### Requirement: The skill describes the review loop

The repo SHALL contain a Claude Code skill that tells the agent to: open the review, wait for feedback, fix and commit for each batch, reply to every comment in the batch, refresh the review, wait again, and stop when the review is approved.

#### Scenario: Batch of comments

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns a batch of three comments
- **THEN** the skill tells it to fix and commit, reply to each of the three threads, refresh the review and wait again

#### Scenario: Approved

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns approved
- **THEN** the skill tells it to stop the loop and report to the developer

#### Scenario: Pending

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns pending
- **THEN** the skill tells it to wait again without asking the developer

### Requirement: The skill covers the awkward cases

The skill SHALL tell the agent what to do when a comment asks a question rather than for a change, when a comment is outdated, when a comment comes from an Azure DevOps thread, and when it disagrees with a comment.

#### Scenario: Question

- **WHEN** a comment asks a question
- **THEN** the skill tells the agent to answer in a reply without changing code, and to leave the thread open

#### Scenario: Azure DevOps thread

- **WHEN** a comment is a reply to an Azure DevOps thread
- **THEN** the skill tells the agent that its reply stays in BranchView and that it must not post to the pull request

### Requirement: Print the skill

The `branchview skill` command SHALL print the skill exactly as shipped, so it can be saved into the agent's skill folder.

#### Scenario: Printing

- **WHEN** the developer runs `branchview skill`
- **THEN** the skill text is printed to standard output and nothing else is printed there

#### Scenario: Same text as the repo

- **WHEN** the printed text is compared with the skill in the repo
- **THEN** they are identical

### Requirement: The agent connection states the loop

The agent connection SHALL state a short form of the review loop in its server instructions, so an agent without the skill still learns the loop.

#### Scenario: Agent without the skill

- **WHEN** an MCP client connects to `branchview`
- **THEN** the server instructions name the tools in loop order and say to stop on approval
