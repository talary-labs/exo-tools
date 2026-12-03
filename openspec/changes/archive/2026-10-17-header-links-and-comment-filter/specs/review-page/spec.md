## MODIFIED Requirements

### Requirement: Review header

The header SHALL have two rows. The first row SHALL show the repo name as its web host names it, else as its main folder is named, and the actions. The repo name, the branch and a remote base SHALL open their web pages in a new window when the host is known. The second row SHALL show the pull request state, the branch, the base, the mode switch and how many changed files are ticked as viewed. The tab title SHALL name the repo and the branch.

#### Scenario: Header content

- **GIVEN** a review of `feature/x` against `main` with 12 changed files, 5 of them ticked, and an open pull request
- **WHEN** the page loads
- **THEN** the second row shows a green "Open" badge with a link to the pull request, `feature/x`, `main` and `5 / 12 viewed`

#### Scenario: No pull request

- **WHEN** the branch has no pull request
- **THEN** the second row starts with a grey "No PR" badge

#### Scenario: Warnings

- **GIVEN** a review in committed mode with a possibly stale base and 3 files with uncommitted changes
- **WHEN** the page loads
- **THEN** the page shows a stale base warning and a warning that 3 uncommitted files are not in the review, with a link that switches to the working tree to see all files

#### Scenario: Linked worktree on Azure DevOps

- **GIVEN** a review of `feature/x` in a linked worktree folder named `feature-x`, of the Azure DevOps repo `Shop.Api`
- **WHEN** the page loads
- **THEN** the header names the repo `Shop.Api` with the Azure DevOps mark
- **AND** `feature/x` and `main` open their branch pages on Azure DevOps in a new window

#### Scenario: Base only on this machine

- **GIVEN** a review against a base branch that has no remote copy
- **WHEN** the page loads
- **THEN** the base name is not a link

### Requirement: Tabs

The page SHALL show tabs under the header in this order: Changed Files, Whole Repo, Agent Notes when the agent made notes in this session, and Pull Request when the branch has a pull request or kept comments from one. Each count on a tab SHALL say on hover what it counts. The open file SHALL stay the same when the developer moves between tabs.

#### Scenario: Back to the file

- **GIVEN** the developer has a file open on Changed Files
- **WHEN** they open the Pull Request tab and then Changed Files again
- **THEN** the same file is open

#### Scenario: Pull Request tab

- **WHEN** the developer opens the Pull Request tab
- **THEN** it shows a "PR Description" section with the pull request's title, author and description, and a "PR Comments" section with the comments that are not on a line of code

#### Scenario: No pull request

- **GIVEN** the branch has no pull request and no kept comments from one
- **WHEN** the page loads
- **THEN** there is no Pull Request tab

#### Scenario: Count hints

- **GIVEN** a branch with 12 changed files and an open pull request
- **WHEN** the developer points at the count on Changed Files
- **THEN** the page says "12 files changed on this branch"
- **AND** the Pull Request tab is the last tab

## ADDED Requirements

### Requirement: Only files with comments

The file list on Changed Files and Whole Repo SHALL have a checkbox that shows only the files with comments of any kind: the developer's, the agent's, agent notes and pull request comments, resolved ones included. It SHALL work together with the name filter.

#### Scenario: Narrow to commented files

- **GIVEN** four changed files: one with a resolved thread, one with a pull request comment, one with an agent note and one with nothing
- **WHEN** the developer ticks "Only files with comments"
- **THEN** the file list shows the first three files and not the fourth
