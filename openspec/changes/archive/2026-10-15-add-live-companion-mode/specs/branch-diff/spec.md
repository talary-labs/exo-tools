## ADDED Requirements

### Requirement: Working tree comparison

The system SHALL be able to compare the working tree of the reviewed branch against the merge base, so uncommitted edits, staged edits and new untracked files count as changes. Files ignored by git SHALL never count as changes.

#### Scenario: Uncommitted edit is shown

- **GIVEN** a working tree review of the checked-out branch
- **WHEN** the developer edits `src/a.cs` and saves it without committing
- **THEN** `src/a.cs` is listed as modified and its branch side shows the saved content

#### Scenario: New untracked file is shown

- **GIVEN** a working tree review
- **WHEN** a new file `src/new.cs` is saved and not yet added to git
- **THEN** `src/new.cs` is listed as added

#### Scenario: Ignored file is not shown

- **GIVEN** a working tree review and `bin/` listed in `.gitignore`
- **WHEN** a build writes `bin/app.dll`
- **THEN** `bin/app.dll` is not listed

#### Scenario: Deleted file is shown

- **GIVEN** a working tree review
- **WHEN** a tracked file `src/old.cs` is deleted from disk
- **THEN** `src/old.cs` is listed as deleted

#### Scenario: Edit undone

- **GIVEN** a working tree review where `src/a.cs` was edited
- **WHEN** the edit is undone so the file matches the merge base again
- **THEN** `src/a.cs` is no longer listed

### Requirement: Working tree is the default for the checked-out branch

The system SHALL open a review in working tree mode when the reviewed branch is checked out in that working tree, and in committed mode otherwise. The developer or the agent SHALL be able to choose the mode.

#### Scenario: Checked-out branch

- **GIVEN** `feature/x` is checked out
- **WHEN** a review of `feature/x` opens without a mode
- **THEN** it opens in working tree mode

#### Scenario: Branch not checked out

- **GIVEN** `feature/y` is not checked out in this working tree
- **WHEN** a review of `feature/y` opens in working tree mode
- **THEN** it opens in committed mode and says why

#### Scenario: Committed mode chosen

- **WHEN** a review of the checked-out branch opens in committed mode
- **THEN** uncommitted edits are not shown, as before this change
