## MODIFIED Requirements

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
