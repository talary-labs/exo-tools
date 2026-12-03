## ADDED Requirements

### Requirement: A failed open gives the branch back

When opening a review fails after this session claimed the branch from another session, the system SHALL release the claim, so no session is left holding a branch whose review is not open.

#### Scenario: Open fails after the claim

- **GIVEN** the developer agreed to take over a branch that another session has open
- **WHEN** the review's saved state cannot be loaded
- **THEN** the open fails and this session does not hold the branch
