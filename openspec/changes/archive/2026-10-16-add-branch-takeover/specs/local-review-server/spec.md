## ADDED Requirements

### Requirement: One session saves a branch's review

The system SHALL let only the session that holds a branch save that branch's review. A session whose review was taken over SHALL stop saving it at once, and SHALL NOT change the saved review afterwards.

#### Scenario: Old session after a take-over

- **GIVEN** a second session took over the review of `feature/x`
- **WHEN** the developer adds a comment on the first session's page
- **THEN** the comment is refused and the saved review is unchanged

#### Scenario: Closing the tab

- **GIVEN** a session has a review of `feature/x` open
- **WHEN** the developer closes the review's browser tab
- **THEN** the session still holds `feature/x`
