## ADDED Requirements

### Requirement: Commit ids in comments link to the commit

A commit id written as code in a comment or reply, such as `3052d6e`, SHALL be a link that opens that commit on the
Commits tab. A short id SHALL open the branch's commit it names. A plain number SHALL NOT be a link.

#### Scenario: A done reply names its commit

- **GIVEN** the agent replied "Done in `3052d6e`"
- **WHEN** the engineer clicks `3052d6e` in the Done list
- **THEN** the Commits tab opens on that commit's changes

#### Scenario: A number is not a commit

- **WHEN** a reply says "see `1234567`"
- **THEN** `1234567` shows as plain code
