## ADDED Requirements

### Requirement: Long lines can wrap

A file shown as lines, as a diff or as a whole file, SHALL have a "Wrap" control at the top right. When it is on, a line wider than the view SHALL continue on the next rows, broken between words where it can, under its one line number. The control SHALL be off until the developer turns it on, and one choice SHALL apply to every file. A preview or a picture SHALL not have the control.

#### Scenario: Wrap a long line

- **GIVEN** `docs/guide.md` with a paragraph on one long line
- **WHEN** the developer presses "Wrap"
- **THEN** the paragraph shows on several rows inside the view, under its one line number

#### Scenario: Comment on a wrapped line

- **GIVEN** "Wrap" is on and line 3 shows on two rows
- **WHEN** the developer clicks line number 3 and saves a comment
- **THEN** the comment is on line 3

#### Scenario: One choice for every file

- **GIVEN** the developer turned on "Wrap" in one file
- **WHEN** the developer opens another file
- **THEN** its long lines wrap too

#### Scenario: Turn it off

- **GIVEN** "Wrap" is on
- **WHEN** the developer presses "Wrap"
- **THEN** each line is on one row again and the view scrolls sideways

#### Scenario: Preview

- **WHEN** the developer previews a Markdown file
- **THEN** there is no "Wrap" control

## MODIFIED Requirements

### Requirement: Long lines scroll sideways

Unless the developer turned on "Wrap", the diff SHALL keep each line on one row and scroll sideways when a line is wider than the view, in both layouts. In the side by side layout both sides SHALL scroll together. When a line is wider than its side, each side SHALL show a horizontal scroll bar that stays at the bottom of the view, even when the file is longer than the view; scrolling either bar SHALL move both sides. Line numbers and threads SHALL stay in place while the code scrolls.

#### Scenario: Long line

- **GIVEN** a diff with a line wider than the view
- **WHEN** the developer scrolls the diff sideways
- **THEN** the code moves and the line numbers and threads do not

#### Scenario: Scroll bars stay in view

- **GIVEN** a long file shown side by side, with a line wider than its side
- **WHEN** the developer looks at the top of the file
- **THEN** a horizontal scroll bar shows under each side at the bottom of the view, and dragging one moves both sides

#### Scenario: Selecting lines side by side

- **GIVEN** the side by side layout
- **WHEN** the developer drags over line numbers 4 to 8
- **THEN** lines 4 to 8 show the selection highlight and the new comment names lines 4 to 8

### Requirement: Remembered page settings

The page SHALL remember the theme, the diff layout, whether long lines wrap, the file list width and whether the file list is hidden, in that browser across reloads and across restarts of ExoCode.

#### Scenario: Restart keeps the settings

- **GIVEN** the developer chose Dark and inline diffs
- **WHEN** ExoCode stops and starts again, and the developer opens a review
- **THEN** the page opens in Dark with inline diffs

#### Scenario: Storage blocked

- **GIVEN** the browser blocks the page from storing settings
- **WHEN** the developer changes the theme
- **THEN** the theme changes for this page and the page keeps working

### Requirement: The centre split is movable

In the side by side diff, the developer SHALL be able to drag the line between the two sides to change how much width each side takes. Each side SHALL keep at least a fifth of the width. A double-click on the line SHALL centre it again. The page SHALL remember the position and use it for every side by side diff. While "Wrap" is on, the sides SHALL keep the remembered position and the line cannot be dragged.

#### Scenario: Drag the line

- **GIVEN** a file shown side by side
- **WHEN** the developer drags the centre line to the left
- **THEN** the base side gets narrower and the branch side gets wider

#### Scenario: Limits

- **WHEN** the developer drags the centre line to the far left of the diff
- **THEN** the base side keeps a fifth of the width

#### Scenario: Remembered

- **GIVEN** the developer moved the centre line
- **WHEN** the developer opens another file side by side, or opens the page again
- **THEN** the centre line is where the developer left it

#### Scenario: Centre again

- **WHEN** the developer double-clicks the centre line
- **THEN** each side takes half the width again
