## ADDED Requirements

### Requirement: Base branch names are checked

The system SHALL refuse a base branch name that is empty or starts with `-` once a `refs/heads/`, `refs/remotes/origin/` or `origin/` prefix is removed, so git never reads it as an option.

#### Scenario: Name that looks like an option

- **WHEN** a review opens with `--upload-pack=touch x` as the base branch
- **THEN** the review does not open and the developer is told the name is not a valid base branch
