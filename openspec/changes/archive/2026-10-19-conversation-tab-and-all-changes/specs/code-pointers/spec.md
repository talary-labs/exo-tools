## MODIFIED Requirements

### Requirement: Agent notes

The agent SHALL be able to attach a short note to a range of lines. The note SHALL be shown next to the highlighted lines when its link is opened.

#### Scenario: Note shown from its link

- **GIVEN** the agent made a note "Retries happen here, three times with backoff" on `src/a.cs` lines 40 to 52
- **WHEN** the developer opens the note's link
- **THEN** the page highlights the lines and shows the note next to them, marked as a note from the agent

#### Scenario: Notes hidden otherwise

- **GIVEN** the agent made notes on `src/a.cs`
- **WHEN** the developer opens `src/a.cs` from the tree
- **THEN** the notes are not shown in the diff

#### Scenario: Notes list

- **GIVEN** the agent made 3 notes in this session
- **WHEN** the developer opens the Conversation tab
- **THEN** its Notes section lists the 3 notes newest first, each opening its lines when picked

#### Scenario: Note text is plain and short

- **WHEN** the agent makes a note longer than 1,000 characters
- **THEN** the note is refused with a message asking for a shorter note
