## ADDED Requirements

### Requirement: Comments on uncommitted code

The developer SHALL be able to comment on uncommitted code in a working tree review. Such a comment SHALL follow its lines while the files keep changing, and SHALL be marked outdated when its lines change, in the same way as comments on commits.

#### Scenario: Comment survives an unrelated edit

- **GIVEN** a comment on line 40 of uncommitted `src/a.cs`
- **WHEN** 3 lines are inserted at the top of `src/a.cs` and the file is saved
- **THEN** the comment is shown on line 43 and is not outdated

#### Scenario: Commented lines change

- **GIVEN** a comment on line 40 of uncommitted `src/a.cs`
- **WHEN** line 40 is changed and saved
- **THEN** the comment is marked outdated and still shows the code it was written on

#### Scenario: Uncommitted code is committed unchanged

- **GIVEN** a comment on line 40 of uncommitted `src/a.cs`
- **WHEN** the file is committed without further edits
- **THEN** the comment stays on line 40 and is not outdated

#### Scenario: Agent sees where the comment was written

- **GIVEN** a comment written on uncommitted code
- **WHEN** the comment is sent to the agent
- **THEN** the feedback says the comment was written on the working tree, and carries the file, lines and code as for any comment
