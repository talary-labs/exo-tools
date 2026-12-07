## MODIFIED Requirements

### Requirement: Markdown preview

A Markdown file SHALL have a "Preview" control that shows the branch side of the file as rendered text in place of its lines. Turning it off SHALL show the lines again.

#### Scenario: Previewing

- **GIVEN** a changed `README.md`
- **WHEN** the developer presses "Preview"
- **THEN** the file is shown as rendered text with its headings, lists and tables

#### Scenario: Other files

- **WHEN** the developer opens `src/a.cs`
- **THEN** there is no "Preview" control
- **AND** an SVG file has one, described under Images shown as pictures

#### Scenario: Pointer to a previewed file

- **GIVEN** the developer is previewing `README.md`
- **WHEN** they open a pointer link to lines of `README.md`
- **THEN** the lines are shown and highlighted

## ADDED Requirements

### Requirement: Comments in the Markdown preview

In the Markdown preview, the developer SHALL be able to comment on a piece of the text: a heading, a paragraph, a list item, a table row or a code block. Each piece SHALL show a comment control when the developer points at it or moves to it with the keyboard. The comment SHALL be on the branch lines that the piece comes from, as if the developer selected those lines in the lines view. A review that is read only SHALL show no comment control.

#### Scenario: Comment on a paragraph

- **GIVEN** the developer previews `docs/guide.md`, where a paragraph is line 3
- **WHEN** the developer points at the paragraph, presses its comment control and saves a comment
- **THEN** the comment shows under the paragraph
- **AND** in the lines view the comment is on line 3

#### Scenario: A piece of several lines

- **GIVEN** a paragraph written on lines 12 to 16
- **WHEN** the developer presses its comment control
- **THEN** the new comment names lines 12 to 16

#### Scenario: List items inside a list item

- **GIVEN** a list item on line 5 with two items inside it on lines 6 and 7
- **WHEN** the developer points at the item on line 6
- **THEN** only that item shows its comment control, and a comment made there is on line 6

### Requirement: Threads show in the Markdown preview

The Markdown preview SHALL show the threads, new comments and explanation notes of the file's branch lines under the piece of text those lines belong to. Lines that belong to no piece, such as a blank line, SHALL count with the piece before them. Threads on base lines, which the preview does not show, SHALL be listed above the preview.

#### Scenario: A thread made in the lines view

- **GIVEN** a thread on line 3 of `docs/guide.md`, where a paragraph is line 3
- **WHEN** the developer presses "Preview"
- **THEN** the thread shows under that paragraph

#### Scenario: A thread on a deleted line

- **GIVEN** a thread on a base line of a changed `README.md`
- **WHEN** the developer presses "Preview"
- **THEN** the thread is listed above the rendered text
