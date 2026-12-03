## MODIFIED Requirements

### Requirement: Closing a session

The agent SHALL be able to close a tool's session when the engineer is done. A closed session's page SHALL take no more
comments and SHALL say it is closed. It SHALL offer no control that changes things, and an edit box open at the close
SHALL close.

#### Scenario: Closed

- **WHEN** the agent closes the session
- **THEN** the page header says "Session closed" and Send to agent is disabled

#### Scenario: An edit is open when the session closes

- **GIVEN** the engineer has the edit box of a follow-up open in ExoRelease
- **WHEN** the agent closes the session
- **THEN** the edit box closes and shows the follow-up as it was, and Refresh and "Not covered, reopen" are gone
