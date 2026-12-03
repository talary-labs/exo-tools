# exocode-review-shortcuts Specification

## Purpose
Lets the developer move through a review and comment without the mouse, with single-key shortcuts that never fire while the developer is typing.

## Requirements

### Requirement: Move between files

The page SHALL open the next file in tree order when the developer presses `j`, and the previous file when the developer presses `k`. Only files the tree currently shows SHALL count.

#### Scenario: Next file

- **GIVEN** the tree shows `src/a.cs`, `src/b.cs` and `src/c.cs` and `src/a.cs` is open
- **WHEN** the developer presses `j`
- **THEN** `src/b.cs` opens and is selected in the tree

#### Scenario: Previous file at the top

- **GIVEN** the first file in the tree is open
- **WHEN** the developer presses `k`
- **THEN** the same file stays open

#### Scenario: Filter applies

- **GIVEN** the filter hides `src/b.cs` and `src/a.cs` is open
- **WHEN** the developer presses `j`
- **THEN** `src/c.cs` opens

### Requirement: Move between comment threads

The page SHALL scroll to the next unresolved thread when the developer presses `n`, and to the previous one when the developer presses `p`, moving across files in tree order and by line within a file.

#### Scenario: Next thread in the same file

- **GIVEN** `src/a.cs` is open with unresolved threads on lines 10 and 40, and the view is at line 1
- **WHEN** the developer presses `n`
- **THEN** the view scrolls to the thread on line 10 and highlights it

#### Scenario: Next thread in another file

- **GIVEN** the view is at the last unresolved thread of `src/a.cs` and `src/c.cs` has an unresolved thread
- **WHEN** the developer presses `n`
- **THEN** `src/c.cs` opens at its first unresolved thread

#### Scenario: Resolved threads are skipped

- **GIVEN** the only thread after the current one is resolved
- **WHEN** the developer presses `n`
- **THEN** the view does not move

### Requirement: Tick as viewed

The page SHALL toggle the viewed tick of the open changed file when the developer presses `v`.

#### Scenario: Tick and untick

- **GIVEN** `src/a.cs` is open and not ticked
- **WHEN** the developer presses `v` twice
- **THEN** the file is ticked after the first press and not ticked after the second

#### Scenario: Unchanged file

- **GIVEN** an unchanged file is open in whole-repo mode
- **WHEN** the developer presses `v`
- **THEN** nothing changes

### Requirement: Comment from the keyboard

The page SHALL open a comment editor on the selected lines when the developer presses `c`, SHALL save the comment when the developer presses Ctrl+Enter (Cmd+Enter on macOS) in the editor, and SHALL cancel the editor when the developer presses Esc.

#### Scenario: Comment on selected lines

- **GIVEN** the developer selected lines 40 to 42 of the branch side
- **WHEN** the developer presses `c`
- **THEN** a comment editor opens under line 42 for lines 40 to 42

#### Scenario: Nothing selected

- **GIVEN** no lines are selected
- **WHEN** the developer presses `c`
- **THEN** no editor opens and a short hint says to select lines first

#### Scenario: Save

- **GIVEN** a comment editor with text
- **WHEN** the developer presses Ctrl+Enter
- **THEN** the comment is saved as a draft

#### Scenario: Cancel

- **GIVEN** a comment editor with text
- **WHEN** the developer presses Esc
- **THEN** the editor closes without saving

### Requirement: Shortcuts do not fire while typing

Single-key shortcuts SHALL do nothing while the focus is in a text field, the filter box or a comment editor. Ctrl+Enter and Esc SHALL still work in a comment editor.

#### Scenario: Typing a j

- **GIVEN** the developer is typing in a comment editor
- **WHEN** the developer types `j`
- **THEN** the letter is typed and the open file does not change

### Requirement: Shortcut help

The page SHALL show an overlay listing every shortcut when the developer presses `?`, and SHALL close it on Esc or `?`.

#### Scenario: Open and close help

- **WHEN** the developer presses `?`
- **THEN** an overlay lists every shortcut with what it does
- **AND** pressing Esc closes it
