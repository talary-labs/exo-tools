## ADDED Requirements

### Requirement: The Preview button shows its state

The Markdown "Preview" button SHALL look like a normal button that can be clicked while it is off, and SHALL be marked as pressed while it is on. It SHALL show a book icon before its name.

#### Scenario: Before the first click

- **GIVEN** a Markdown file is open and the preview is off
- **WHEN** the developer looks at the Preview button
- **THEN** it looks like a normal button, not a greyed out one, with a book icon before its name

#### Scenario: Preview on

- **WHEN** the developer presses "Preview"
- **THEN** the button is marked as pressed
