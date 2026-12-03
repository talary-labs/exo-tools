## ADDED Requirements

### Requirement: Every tool can be finished

Every tool SHALL have a Finish control in its header that ends the session's work in one step, as ExoCode's Finish
review does. It SHALL ask first, naming what it ends and any drafts it sends. Finishing SHALL end the tool's open
work, send the drafts, tell the agent once that the engineer is done, and stop everything the tool does on its own.
The agent SHALL then close the session and sum up in the chat where each item got to.

#### Scenario: Finish asks first

- **WHEN** the engineer presses Finish
- **THEN** the tool asks, naming what finishing ends, before it ends anything

#### Scenario: The agent wraps up

- **GIVEN** the engineer confirmed Finish
- **WHEN** the agent waits for feedback
- **THEN** it is told the engineer finished, closes the session, and sums up each item in the chat
