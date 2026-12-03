# Spec Delta

## ADDED Requirements

### Requirement: Large branches stay quick

The page SHALL open a review of 2,000 changed files in under 2 seconds on a typical developer machine once the server has the file list, and SHALL scroll and filter the tree without visible delay.

#### Scenario: Many files

- **GIVEN** a branch with 2,000 changed files
- **WHEN** the developer opens the review
- **THEN** the tree and the first file are shown within 2 seconds
- **AND** scrolling the tree from top to bottom does not stall

#### Scenario: Filter on many files

- **GIVEN** a review of 2,000 changed files
- **WHEN** the developer types in the filter box
- **THEN** the tree updates after each key without visible delay

### Requirement: File content loads when needed

The page SHALL load a file's content only when the developer opens that file, and SHALL load the next file in tree order in the background so `j` is instant.

#### Scenario: Opening a review

- **GIVEN** a review of 300 changed files
- **WHEN** the page loads
- **THEN** only the first file's content is loaded

#### Scenario: Next file is ready

- **GIVEN** the developer has `src/a.cs` open and `src/b.cs` is next in the tree
- **WHEN** the developer presses `j`
- **THEN** `src/b.cs` shows without a loading state

### Requirement: Long diffs stay usable

The page SHALL show a diff of up to 5,000 lines without freezing the page, and SHALL show the diff before syntax colours are applied when colouring would delay it.

#### Scenario: Long diff

- **GIVEN** a changed file with a 4,000 line diff
- **WHEN** the developer opens it
- **THEN** the diff text is readable within 1 second
- **AND** syntax colours appear without blocking scrolling
