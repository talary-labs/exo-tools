## MODIFIED Requirements

### Requirement: Open a review

The `open_review` tool SHALL open a review of a branch in a repo, open it in the developer's browser, or switch the session's open review page to it, and return the review id, the review address, the branch, the base, the number of changed files and the pull request link when one is known. The branch SHALL default to the checked-out branch and the base to the default branch. Opening a closed review SHALL start a new round: a finish from the earlier round SHALL be withdrawn.

#### Scenario: Current branch

- **GIVEN** a repo with `feature/x` checked out and 12 changed files against `main`
- **WHEN** the agent calls `open_review` with only the repo path
- **THEN** the browser opens the review of `feature/x`
- **AND** the result holds the review id, the address, `feature/x`, `main` and 12 changed files

#### Scenario: Same review again

- **GIVEN** the agent already opened a review of `feature/x` and the page is open in the browser
- **WHEN** the agent calls `open_review` for `feature/x` again
- **THEN** the same review id is returned, existing comments are kept and no second browser tab opens

#### Scenario: Another review in the same session

- **GIVEN** the review page of `feature/x` is open in the browser
- **WHEN** the agent calls `open_review` for `feature/y` in the same session
- **THEN** that page switches to the review of `feature/y`
- **AND** no second browser tab opens

#### Scenario: Not a repo or unknown branch

- **WHEN** the agent calls `open_review` with a folder that is not a git repo, or a branch that does not exist
- **THEN** the call fails with a message that says which

#### Scenario: Reopening a closed review

- **GIVEN** a review the agent closed
- **WHEN** the agent calls `open_review` for the same branch
- **THEN** the review is open again with its comments

#### Scenario: Reopening a review finished in an earlier round

- **GIVEN** a review the developer finished on 17 Oct, which was then closed
- **WHEN** an agent calls `open_review` for the same branch
- **THEN** the review is no longer finished
- **AND** the agent's watcher waits for new comments instead of ending at once

