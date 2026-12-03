## ADDED Requirements

### Requirement: Conversation items fit the width

On the Conversation tab, a long file path SHALL wrap, and the lines and buttons beside it SHALL stay on one row. Every section SHALL be as wide as the Drafts and With the agent pair.

#### Scenario: Long path

- **GIVEN** an explanation step on a file with a path longer than the card is wide
- **WHEN** the developer opens the Conversation tab
- **THEN** the path wraps and "lines 40-46" shows on one row

#### Scenario: Wide screen

- **GIVEN** a monitor wide enough for Drafts and With the agent side by side
- **WHEN** the developer opens the Conversation tab with an explanation
- **THEN** the Explanations section is as wide as the Drafts and With the agent pair
