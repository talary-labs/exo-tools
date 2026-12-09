## ADDED Requirements

### Requirement: A leftover session file of another program

The system SHALL treat the session that had a branch open as ended when the process its file names is now another program, including a program the system does not let ExoCode ask about.

#### Scenario: The process number went to a protected program

- **GIVEN** the session that had a review of `feature/x` open ended without closing it
- **AND** the computer gave its process number to a system program the engineer's account may not ask about
- **WHEN** an agent opens a review of `feature/x`
- **THEN** the review opens without asking to take over

### Requirement: A failed call says why

A tool call that fails SHALL tell the agent the reason, also when ExoCode did not expect the failure.

#### Scenario: Unexpected failure

- **WHEN** a tool call fails for a reason ExoCode did not expect
- **THEN** the error the agent gets says what went wrong
