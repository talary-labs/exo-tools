## ADDED Requirements

### Requirement: New and deleted files show in one column

A new file and a deleted file SHALL show their lines in one column, in both layouts. Such a file SHALL NOT offer the choice between "Side by side" and "Inline". A file that changed SHALL keep the layout the developer chose.

#### Scenario: New file side by side

- **GIVEN** the developer chose the side by side layout
- **WHEN** the developer opens a file the branch adds
- **THEN** the file's lines show in one column, with no empty half
- **AND** the file header does not offer "Side by side" or "Inline"

#### Scenario: Deleted file side by side

- **GIVEN** the developer chose the side by side layout
- **WHEN** the developer opens a file the branch deletes
- **THEN** the file's lines show in one column, with no empty half

#### Scenario: Changed file

- **GIVEN** the developer chose the side by side layout
- **WHEN** the developer opens a file the branch changes
- **THEN** the diff shows side by side and the layout choice is offered
