## ADDED Requirements

### Requirement: A leftover claim of another program

A tool SHALL treat the process that held its work as ended when the process its claim names is now another program, including a program the system does not let the tool ask about.

#### Scenario: The process number went to a protected program

- **GIVEN** the process that held the tool ended without giving it up
- **AND** the computer gave its process number to a system program the engineer's account may not ask about
- **WHEN** the agent opens the tool
- **THEN** the tool opens without asking to take over

### Requirement: A failed call says why

A tool call that fails SHALL tell the agent the reason, also when the tool did not expect the failure.

#### Scenario: Unexpected failure

- **WHEN** a tool call fails for a reason the tool did not expect
- **THEN** the error the agent gets says what went wrong
