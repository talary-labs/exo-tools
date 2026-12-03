## ADDED Requirements

### Requirement: The centre split is movable

In the side by side diff, the developer SHALL be able to drag the line between the two sides to change how much width each side takes. Each side SHALL keep at least a fifth of the width. A double-click on the line SHALL centre it again. The page SHALL remember the position and use it for every side by side diff.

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
