## ADDED Requirements

### Requirement: A reopened review shows what is saved

When a session opens a review that it closed before, the review SHALL show the saved state, including every change other sessions made while it was closed.

#### Scenario: Changes from another session

- **GIVEN** session A closed the review of a branch
- **AND** session B then opened the review, replied to an explanation step, dismissed the explanation and closed the review
- **WHEN** session A opens the review again
- **THEN** the explanation does not show
- **AND** the reply from session B shows in its thread
