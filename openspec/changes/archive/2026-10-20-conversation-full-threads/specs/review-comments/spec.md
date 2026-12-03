## MODIFIED Requirements

### Requirement: Resolve and reopen threads

The system SHALL let the developer and the agent mark a thread as resolved and reopen it. A resolved thread SHALL fold down to one line that can be expanded, and an expanded folded thread SHALL fold again from a down arrow at its top.

#### Scenario: Developer resolves

- **WHEN** the developer resolves a thread
- **THEN** the thread folds down to one line showing its first words and that it is resolved

#### Scenario: Fold again

- **GIVEN** the developer expanded a resolved thread
- **WHEN** they click the down arrow at its top
- **THEN** the thread folds down to one line again

#### Scenario: Agent resolves

- **WHEN** the agent replies to a thread and asks for it to be resolved
- **THEN** the reply is added and the thread is shown as resolved

#### Scenario: Reopening

- **GIVEN** a resolved thread
- **WHEN** the developer reopens it
- **THEN** the thread is shown in full again

#### Scenario: Thread with only drafts

- **GIVEN** a thread whose only comment is a draft
- **WHEN** the page is shown
- **THEN** the thread cannot be resolved, and it shows no Reply or Resolve button, only the draft's Edit and Delete
