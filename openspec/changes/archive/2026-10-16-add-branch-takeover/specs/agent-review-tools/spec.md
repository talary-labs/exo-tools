## ADDED Requirements

### Requirement: Branch open in another session

The system SHALL refuse to open a review of a branch whose review another running BranchView session has open, unless the agent asks to take it over. The refusal SHALL say when the other session started and tell the agent to ask the developer before taking over.

#### Scenario: Second session opens the same branch

- **GIVEN** a Claude Code session has a review of `feature/x` open
- **WHEN** an agent in a second session opens a review of `feature/x`
- **THEN** the open fails and says the branch is open in another session, and that the agent can take it over if the developer agrees

#### Scenario: Taking over

- **GIVEN** a Claude Code session has a review of `feature/x` open with three threads
- **WHEN** an agent in a second session opens a review of `feature/x` and asks to take it over
- **THEN** the review opens in the second session with the three threads

#### Scenario: Other session ended

- **GIVEN** the session that had a review of `feature/x` open has ended or crashed
- **WHEN** an agent in another session opens a review of `feature/x`
- **THEN** the review opens without asking to take over

#### Scenario: Agent of a taken-over review

- **GIVEN** the review the agent works on was taken over by another session
- **WHEN** the agent waits for feedback or replies to a comment
- **THEN** the call fails and says the review moved to another session and must not be reopened unless the developer asks
