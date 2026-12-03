## MODIFIED Requirements

### Requirement: Review header

The header SHALL have two rows. The first row SHALL be the frame every tool shares: the ExoBranch icon and name, the
drop-down of the session's reviews, a session summary, the theme list, the agent status, Send to agent, and then
ExoBranch's own Quick start and Finish review buttons. The second row SHALL show the repo name as its web host names it,
else as its main folder is named, the pull request state, the branch, the base, the mode switch and how many changed
files are ticked as viewed. The repo name, the branch and a remote base SHALL open their web pages in a new window when
the host is known. The tab title SHALL name the repo and the branch.

#### Scenario: Header content

- **GIVEN** a review of `feature/x` against `main` with 12 changed files, 5 of them ticked, and an open pull request
- **WHEN** the page loads
- **THEN** the second row shows the repo name, a green "Open" badge with a link to the pull request, `feature/x`,
  `main` and `5 / 12 viewed`

#### Scenario: No pull request

- **WHEN** the branch has no pull request
- **THEN** the second row shows a grey "No PR" badge

#### Scenario: Warnings

- **GIVEN** a review in committed mode with a possibly stale base and 3 files with uncommitted changes
- **WHEN** the page loads
- **THEN** the page shows a stale base warning and a warning that 3 uncommitted files are not in the review, with a link that switches to the working tree to see all files

#### Scenario: Linked worktree on Azure DevOps

- **GIVEN** a review of `feature/x` in a linked worktree folder named `feature-x`, of the Azure DevOps repo `Shop.Api`, with an open pull request
- **WHEN** the page loads
- **THEN** the header names the repo `Shop.Api`, and the pull request link starts with the Azure DevOps mark
- **AND** `feature/x` and `main` open their branch pages on Azure DevOps in a new window

#### Scenario: Base only on this machine

- **GIVEN** a review against a base branch that has no remote copy
- **WHEN** the page loads
- **THEN** the base name is not a link

#### Scenario: Session summary

- **GIVEN** the session has two reviews open and one of them needs the developer
- **WHEN** the page loads
- **THEN** the first row says the session has 2 reviews and 1 needs you

### Requirement: Agent activity

The page SHALL show the agent status that every tool shares: Agent is waiting, Agent is working, Sent, not taken yet,
Agent is not waiting, or Review closed. Clicking the status SHALL open the panel that explains each value. The agent
SHALL count as waiting for the review while it blocks on a wait for feedback or while its watch command runs.

#### Scenario: Agent waiting

- **WHEN** the agent starts waiting for feedback
- **THEN** the header says "Agent is waiting"

#### Scenario: Agent waiting through the watch command

- **WHEN** the agent runs the watch command for the review in the background
- **THEN** the header says "Agent is waiting"

#### Scenario: Agent picked up the batch

- **GIVEN** the developer sent a batch
- **WHEN** the agent receives it
- **THEN** the header says "Agent is working"

#### Scenario: Taken over

- **WHEN** another session takes over the review
- **THEN** the header says "Review closed"

## ADDED Requirements

### Requirement: A finished review says so on the branch line

After the developer finishes the review, the second row SHALL say "Finished at" and the short commit the review was
finished at, until the developer reopens the review. The agent status SHALL keep showing what the agent does.

#### Scenario: Finished

- **GIVEN** the review is at commit `a1b2c3d`
- **WHEN** the developer presses Finish review with no drafts
- **THEN** the second row says "Finished at a1b2c3d"
- **AND** the header shows Reopen review in place of Finish review
