## ADDED Requirements

### Requirement: Taken-over review

The page of a review that another session took over SHALL say that the review moved to another session, and SHALL turn off commenting, sending and approving. Files and threads stay readable.

#### Scenario: Page of the old session

- **GIVEN** the developer has the first session's review page open
- **WHEN** a second session takes the review over
- **THEN** within a few seconds the page says the review moved to another session and commenting is turned off
