## ADDED Requirements

### Requirement: Dismissing done threads

Each item in the Done section of the Conversation tab SHALL offer Dismiss, and the Done section SHALL offer Dismiss all. A dismissed thread SHALL leave the Done list and SHALL stay in the diff. A dismissed thread that gets a new comment SHALL show on the Conversation tab again. Dismiss and Dismiss all SHALL be text links, like Edit and Delete on a draft, and SHALL NOT show on a closed review.

#### Scenario: Dismiss one thread

- **GIVEN** the Done section lists two threads
- **WHEN** the developer presses Dismiss on the first thread
- **THEN** only the second thread is listed under Done
- **AND** the first thread still shows in the diff

#### Scenario: Dismiss all

- **GIVEN** the Done section lists two threads
- **WHEN** the developer presses Dismiss all
- **THEN** the Done section does not show

#### Scenario: New comment

- **GIVEN** the developer dismissed a done thread
- **WHEN** the agent replies in the thread
- **THEN** the thread shows on the Conversation tab again
