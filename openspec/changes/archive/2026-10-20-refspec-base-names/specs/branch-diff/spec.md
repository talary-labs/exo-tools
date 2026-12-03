## MODIFIED Requirements

### Requirement: Base branch names are checked

The system SHALL refuse a base branch name, once a `refs/heads/`, `refs/remotes/origin/` or `origin/` prefix is removed, that is empty, starts with `-` or `+`, or holds text git never allows in a branch name, such as `:`, `..` or a space. So git never reads the name as an option or a refspec.

#### Scenario: Name that looks like an option

- **WHEN** a review opens with `--upload-pack=touch x` as the base branch
- **THEN** the review does not open and the developer is told the name is not a valid base branch

#### Scenario: Name that is a refspec

- **WHEN** a review opens with `+main:refs/heads/feature-x` as the base branch
- **THEN** the review does not open, and no local branch is changed
