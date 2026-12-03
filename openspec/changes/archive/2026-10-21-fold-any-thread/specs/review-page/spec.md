## ADDED Requirements

### Requirement: Every thread can be folded

Every thread SHALL have a fold arrow in its header. A folded thread SHALL show as one row with its first author and a preview, and pressing the row SHALL open it again. Resolved threads and threads closed in Azure DevOps SHALL start folded; other threads SHALL start open.

#### Scenario: Fold an open thread

- **GIVEN** an open thread shows in the diff
- **WHEN** the developer presses its fold arrow
- **THEN** the thread shows as one row
- **AND** pressing the row shows the whole thread again
