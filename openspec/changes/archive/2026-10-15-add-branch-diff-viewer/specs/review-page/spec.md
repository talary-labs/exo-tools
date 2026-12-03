## ADDED Requirements

### Requirement: Review header

The page SHALL show which branch is being reviewed, the base it is compared with, the merge base commit, and how many changed files are ticked as viewed.

#### Scenario: Header content

- **GIVEN** a review of `feature/x` against `main` with 12 changed files, 5 of them ticked
- **WHEN** the page loads
- **THEN** the header shows `feature/x`, `main`, the short merge base commit and `5 / 12 viewed`

#### Scenario: Warnings

- **GIVEN** a review with a possibly stale base and 3 files with uncommitted changes
- **WHEN** the page loads
- **THEN** the page shows a stale base warning and a warning that 3 uncommitted files are not in the review

### Requirement: Folder tree

The page SHALL show the files in a folder tree that the developer can expand and collapse, as in the Azure DevOps and GitHub pull request file views.

#### Scenario: Changed files only

- **WHEN** the page loads
- **THEN** the tree shows only changed files and the folders that hold them
- **AND** each changed file shows its kind of change (added, modified, deleted or renamed)

#### Scenario: Single-child folders are joined

- **GIVEN** changed files only under `src/Orders/Handlers`, with no other files in `src` or `src/Orders`
- **WHEN** the tree is shown
- **THEN** the folders appear as one row `src/Orders/Handlers`

#### Scenario: Whole repo

- **WHEN** the developer switches the tree to the whole repo
- **THEN** every file in the branch is shown
- **AND** changed files and the folders that hold them are marked so they stand out

#### Scenario: Filter

- **WHEN** the developer types `Handler` in the filter box
- **THEN** the tree shows only files whose path contains `Handler`, ignoring case

#### Scenario: Folder progress

- **GIVEN** a folder with 4 changed files, 1 of them ticked as viewed
- **WHEN** the tree is shown
- **THEN** the folder shows `1/4`

### Requirement: One file at a time

The page SHALL show one file at a time. A changed file is shown as a diff; an unchanged file is shown as read-only code.

#### Scenario: Opening a changed file

- **WHEN** the developer selects a changed file in the tree
- **THEN** the file's diff is shown with syntax colours

#### Scenario: Diff layout

- **WHEN** the developer switches between side-by-side and inline
- **THEN** the diff is redrawn in that layout
- **AND** the choice is remembered for the next file and the next visit

#### Scenario: Opening an unchanged file

- **GIVEN** the tree shows the whole repo
- **WHEN** the developer selects an unchanged file
- **THEN** the file is shown as read-only code with syntax colours and no diff

#### Scenario: First file

- **WHEN** the page loads for a review with changed files
- **THEN** the first changed file in tree order is shown

#### Scenario: Selected file is in the address

- **GIVEN** the developer has `src/a.cs` open
- **WHEN** the developer reloads the page
- **THEN** `src/a.cs` is open again

#### Scenario: Large and binary files

- **WHEN** the developer selects a large file
- **THEN** the page shows its size and a button to load it
- **AND** for a binary file the page says that the file is binary

### Requirement: Viewed ticks

The page SHALL let the developer tick each changed file as viewed. A tick SHALL be kept until the content of that file on the branch changes.

#### Scenario: Ticking a file

- **WHEN** the developer ticks `src/a.cs` as viewed
- **THEN** the tree and the header count show the tick
- **AND** the tick is still there after the page is closed and the review is opened again

#### Scenario: File changes after it was ticked

- **GIVEN** `src/a.cs` is ticked as viewed
- **WHEN** a new commit on the branch changes `src/a.cs`
- **THEN** the tick on `src/a.cs` is cleared

#### Scenario: Other files keep their ticks

- **GIVEN** `src/a.cs` and `src/b.cs` are ticked as viewed
- **WHEN** a new commit on the branch changes only `src/a.cs`
- **THEN** `src/b.cs` is still ticked

### Requirement: Live refresh

The page SHALL update by itself when the reviewed branch gets new commits.

#### Scenario: New commit lands

- **GIVEN** the page is open
- **WHEN** a new commit lands on the reviewed branch
- **THEN** the header, tree and open file update within 5 seconds without a page reload
- **AND** the developer stays on the same file if it still exists

#### Scenario: Open file was removed

- **GIVEN** the developer has `src/a.cs` open
- **WHEN** a new commit makes `src/a.cs` no longer changed
- **THEN** the page shows the first changed file instead
