# exocode-branch-diff Specification

## Purpose
Decides what the developer sees in a review: which files the branch changed compared with its base branch (counted from where the branch was cut), either as committed or including uncommitted edits in the working tree, and the base and branch content of each file.

## Requirements

### Requirement: Default branch as the base

The system SHALL compare the reviewed branch against the repo's default branch unless the developer names a different base branch. A base named with its remote, such as `origin/main`, SHALL mean the same branch as `main`.

#### Scenario: Default branch comes from the remote

- **GIVEN** a repo whose remote reports `develop` as its default branch
- **WHEN** a review opens without a base branch
- **THEN** the review compares against `develop`

#### Scenario: Remote does not report a default branch

- **GIVEN** a repo with no remote and a local branch called `main`
- **WHEN** a review opens without a base branch
- **THEN** the review compares against `main`

#### Scenario: Fallback to master

- **GIVEN** a repo with no remote, no `main` branch and a local branch called `master`
- **WHEN** a review opens without a base branch
- **THEN** the review compares against `master`

#### Scenario: Developer names the base

- **WHEN** a review opens with `release/2.0` as the base branch
- **THEN** the review compares against `release/2.0`

#### Scenario: Base named with its remote

- **GIVEN** a repo cloned from a remote with a `develop` branch
- **WHEN** a review opens with `origin/develop` as the base branch
- **THEN** the review compares against the up-to-date remote copy of `develop`, and names the base `develop`

#### Scenario: No base can be found

- **GIVEN** a repo with no remote default branch, no `main` and no `master`
- **WHEN** a review opens without a base branch
- **THEN** the review does not open and the developer is told to name a base branch

### Requirement: Up-to-date base

The system SHALL try to bring the remote copy of the base branch up to date when a review opens, and SHALL compare against the remote copy when it exists.

#### Scenario: Remote copy refreshed

- **GIVEN** a repo with a reachable remote
- **WHEN** a review opens
- **THEN** the remote copy of the base branch is fetched before the comparison

#### Scenario: Remote cannot be reached

- **GIVEN** a repo whose remote cannot be reached
- **WHEN** a review opens
- **THEN** the review compares against the last known copy of the base branch
- **AND** the review is marked as having a possibly stale base

#### Scenario: Fetch never asks for credentials

- **GIVEN** a repo whose remote needs a login that is not cached
- **WHEN** a review opens
- **THEN** no login prompt appears and the review continues as if the remote could not be reached

### Requirement: Changes are measured from the merge base

The system SHALL treat as changed exactly the files that differ between the merge base of the two branches and the tip of the reviewed branch.

#### Scenario: Base branch moved on after the branch was cut

- **GIVEN** a branch that changed `a.cs`
- **AND** the base branch later changed `b.cs`
- **WHEN** the review opens
- **THEN** only `a.cs` is listed as changed

#### Scenario: Kinds of change

- **GIVEN** a branch that adds `new.cs`, edits `edit.cs`, deletes `old.cs` and renames `x.cs` to `y.cs`
- **WHEN** the review opens
- **THEN** the files are listed as added, modified, deleted and renamed (from `x.cs` to `y.cs`)

#### Scenario: Branch with no changes

- **GIVEN** a branch with no commits beyond the base
- **WHEN** the review opens
- **THEN** the review opens with no changed files

### Requirement: Committed mode shows committed content only

In committed mode, the system SHALL show only committed content of the reviewed branch, and SHALL report how many files have uncommitted changes when the branch is checked out.

#### Scenario: Uncommitted edits are not shown

- **GIVEN** the reviewed branch is checked out with an uncommitted edit to `a.cs`
- **WHEN** the developer opens `a.cs`
- **THEN** the committed content is shown
- **AND** the review reports one file with uncommitted changes

#### Scenario: Branch not checked out

- **GIVEN** the reviewed branch is not checked out in this working tree
- **WHEN** the review opens
- **THEN** the review shows the branch's committed content and reports no uncommitted changes

### Requirement: File content for each side

The system SHALL provide the content of a changed file as it is at the merge base and as it is at the branch tip, and SHALL provide the content of any file in the branch tip for whole-repo browsing.

#### Scenario: Modified file

- **WHEN** the developer opens a modified file
- **THEN** the base side shows the merge base content and the branch side shows the branch tip content

#### Scenario: Added or deleted file

- **WHEN** the developer opens an added file
- **THEN** the base side is empty
- **AND** for a deleted file the branch side is empty

#### Scenario: Binary file

- **WHEN** the developer opens a binary file that is not an image
- **THEN** no content is shown and the file is marked as binary

#### Scenario: Very large file

- **GIVEN** a file over 1 MB or over 5,000 lines
- **WHEN** it appears in the review
- **THEN** it is marked as large and its content loads only when the developer asks for it

### Requirement: Whole-repo listing

The system SHALL list every file in the branch tip so the developer can browse unchanged files.

#### Scenario: Unchanged file in the listing

- **GIVEN** a branch that does not change `README.md`
- **WHEN** the developer lists the whole repo
- **THEN** `README.md` is listed and can be opened read-only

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
- **THEN** uncommitted edits are not shown

### Requirement: Base branch names are checked

The system SHALL refuse a base branch name that is empty, starts with `-` or `+`, or holds text git never allows in a branch name, such as `:`, `..` or a space. A base name SHALL never be able to run a command or change a branch.

#### Scenario: Name that looks like an option

- **WHEN** a review opens with `--upload-pack=touch x` as the base branch
- **THEN** the review does not open and the developer is told the name is not a valid base branch

#### Scenario: Name that would change a branch

- **WHEN** a review opens with `+main:refs/heads/feature-x` as the base branch
- **THEN** the review does not open, and no local branch is changed
