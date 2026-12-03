## ADDED Requirements

### Requirement: Mode switch

The page SHALL show whether the review is of the working tree or of committed code, and SHALL let the developer switch between the two when the branch is checked out.

#### Scenario: Switching to committed code

- **GIVEN** a working tree review with uncommitted edits
- **WHEN** the developer switches to committed code
- **THEN** the tree and the open file show only committed content
- **AND** the switch is kept for this review when the page is reloaded

#### Scenario: Switch not offered

- **GIVEN** a review of a branch that is not checked out
- **WHEN** the page loads
- **THEN** the page shows committed code and the switch is disabled with the reason

#### Scenario: Uncommitted marker

- **GIVEN** a working tree review
- **WHEN** a changed file has uncommitted edits
- **THEN** the tree marks that file as uncommitted

### Requirement: Live updates on save

The page SHALL update by itself when files in the working tree change, in working tree mode.

#### Scenario: Agent saves a file

- **GIVEN** the page is open in working tree mode
- **WHEN** the agent saves a change to `src/a.cs`
- **THEN** the tree and, if it is open, the diff of `src/a.cs` update within 3 seconds without a page reload
- **AND** the developer stays on the same file and scroll position when the file still exists

#### Scenario: Many saves in a row

- **GIVEN** the page is open in working tree mode
- **WHEN** 50 files are saved within one second
- **THEN** the page updates once after the burst, not 50 times
