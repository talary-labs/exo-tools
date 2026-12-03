## ADDED Requirements

### Requirement: Reviews saved by PreMerge are kept

The system SHALL open a review saved by PreMerge, the tool's earlier name, with its threads, comments, viewed ticks and approval.

#### Scenario: First open after the rename

- **GIVEN** a branch has a review saved by PreMerge with two threads
- **WHEN** the agent opens a review of that branch with BranchView
- **THEN** the two threads are shown as the developer's threads, with their comments
