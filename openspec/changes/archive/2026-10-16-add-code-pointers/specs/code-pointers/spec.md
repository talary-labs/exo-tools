## ADDED Requirements

### Requirement: Pointer links

The system SHALL let the agent build a link that opens the review page at a file and highlights a range of lines on the base or branch side. A plain link SHALL need no stored note.

#### Scenario: Plain link

- **GIVEN** the review page has been opened in this browser
- **WHEN** the developer opens a link to `src/a.cs` lines 40 to 52 on the branch side
- **THEN** the page shows `src/a.cs`, scrolls to line 40 and highlights lines 40 to 52

#### Scenario: Link to an unchanged file

- **WHEN** the developer opens a link to lines in a file the branch did not change
- **THEN** the page switches to the whole repo tree and shows that file with the lines highlighted

#### Scenario: Lines past the end of the file

- **WHEN** the developer opens a link to lines 900 to 910 of a 300-line file
- **THEN** the page shows the file and says the lines no longer exist

#### Scenario: Link carries no secret

- **WHEN** the agent builds a link
- **THEN** the link does not contain the session token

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
- **WHEN** the developer opens the list of the agent's notes
- **THEN** the 3 notes are listed newest first, each opening its lines when picked

#### Scenario: Note text is plain and short

- **WHEN** the agent makes a note longer than 1,000 characters
- **THEN** the note is refused with a message asking for a shorter note

### Requirement: Notes follow the code

A note SHALL stay on its lines while the code changes, and SHALL say so when its lines changed, in the same way as comment threads.

#### Scenario: Unrelated edit above the note

- **GIVEN** a note on lines 40 to 52 of `src/a.cs`
- **WHEN** 2 lines are added at the top of the file
- **THEN** the note's link highlights lines 42 to 54

#### Scenario: Noted lines changed

- **GIVEN** a note on lines 40 to 52 of `src/a.cs`
- **WHEN** line 45 is changed
- **THEN** the note's link shows the note with a label that the code changed since the note was written

### Requirement: Notes last for one session

Notes SHALL belong to the agent session that made them. They SHALL NOT be saved in the review state, SHALL NOT be sent to the agent as feedback, and SHALL be gone when the server stops.

#### Scenario: Server restarts

- **GIVEN** the agent made notes and the session ended
- **WHEN** a new session opens the same review
- **THEN** the review has no notes from the earlier session

#### Scenario: Send does not include notes

- **GIVEN** the agent made 2 notes and the developer wrote 1 draft comment
- **WHEN** the developer sends to the agent
- **THEN** the feedback holds only the draft comment

### Requirement: Replying to a note

The developer SHALL be able to reply to a note. The reply SHALL start a normal draft comment thread on the same lines, and the feedback SHALL carry the note text so the agent knows what the developer is answering.

#### Scenario: Reply becomes a thread

- **GIVEN** a note on `src/a.cs` lines 40 to 52
- **WHEN** the developer replies "Why three times?" and sends
- **THEN** the agent receives a comment on `src/a.cs` lines 40 to 52 with the body "Why three times?" and the note as the comment it replies to

### Requirement: Note limit

The system SHALL cap the notes the agent can make in one session at 20 per review, and SHALL tell the agent when the cap is reached.

#### Scenario: Cap reached

- **GIVEN** the agent made 20 notes in this session
- **WHEN** the agent asks for another note
- **THEN** the request is refused with a message to use plain links or reuse an earlier note
- **AND** plain links still work
