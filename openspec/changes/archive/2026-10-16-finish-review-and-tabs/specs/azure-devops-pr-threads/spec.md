## ADDED Requirements

### Requirement: Pull request description

The review data SHALL carry the pull request's description and author, so the page can show them.

#### Scenario: Description read

- **WHEN** the branch has a pull request with a description
- **THEN** the review data includes the description as Markdown and the author's name

## MODIFIED Requirements

### Requirement: Where Azure DevOps threads appear

A thread on a file and lines SHALL be shown in that file's diff on the side and lines it refers to. A thread with no file SHALL be listed on the Pull Request tab. The Pull Request tab SHALL also list threads that cannot be placed on the local code.

#### Scenario: Thread on the changed side

- **GIVEN** an Azure DevOps thread on line 108 of the changed version of `test/Foo.cs`
- **WHEN** the developer opens `test/Foo.cs`
- **THEN** the thread is shown under line 108 on the branch side

#### Scenario: Thread on the original side

- **GIVEN** an Azure DevOps thread on line 20 of the original version of `src/Bar.cs`
- **WHEN** the developer opens `src/Bar.cs`
- **THEN** the thread is shown under line 20 on the base side

#### Scenario: Thread without a file

- **GIVEN** an Azure DevOps thread on the pull request as a whole
- **WHEN** the developer opens the Pull Request tab
- **THEN** the thread is listed under "PR Comments"

#### Scenario: Overview count

- **GIVEN** two threads without a file and one thread that cannot be placed
- **WHEN** the page loads
- **THEN** the Pull Request tab shows 3

### Requirement: Threads follow the local branch

When the pull request's latest iteration was made from a different commit than the local branch tip, the system SHALL move each Azure DevOps thread to the matching local lines, and SHALL mark a thread outdated and list it on the Pull Request tab when its lines changed or its commit is not available locally.

#### Scenario: Local commits above the thread

- **GIVEN** a thread on line 108 of `test/Foo.cs` at the pull request's latest iteration
- **AND** a local commit, not yet pushed, inserts 2 lines at line 10 of `test/Foo.cs`
- **WHEN** the review loads its threads
- **THEN** the thread is shown on line 110

#### Scenario: Local commit changes the thread's lines

- **GIVEN** a thread on line 108 of `test/Foo.cs` at the pull request's latest iteration
- **AND** a local commit changes line 108
- **WHEN** the review loads its threads
- **THEN** the thread is marked outdated and listed on the Pull Request tab

#### Scenario: Branch and pull request match

- **GIVEN** the local branch tip is the pull request's latest iteration commit
- **WHEN** the review loads its threads
- **THEN** every thread is shown on the lines Azure DevOps reports

### Requirement: When threads are fetched

The system SHALL fetch the pull request and its threads when a review opens, when the agent refreshes the review, when the developer presses the refresh icon on the Pull Request tab or Try again on the Azure DevOps notice, and every five minutes while a page shows the review. When the developer comes back to the page and the comments are five minutes old or more, the page SHALL fetch them at once. The system SHALL NOT fetch them on the regular check for new commits, and SHALL NOT fetch them on its own while the az CLI is missing or not logged in; new local commits SHALL move the threads already fetched.

#### Scenario: Developer refreshes

- **GIVEN** a colleague added a comment in Azure DevOps after the review opened
- **WHEN** the developer presses the refresh icon on the Pull Request tab
- **THEN** the new comment appears without a page reload

#### Scenario: Agent refreshes

- **WHEN** the agent refreshes the review
- **THEN** the pull request threads are fetched again

#### Scenario: Comments get old while the page is open

- **GIVEN** a page shows the review and the comments were fetched five minutes ago
- **WHEN** the server next checks its open reviews
- **THEN** it fetches the pull request comments again

#### Scenario: No page open

- **GIVEN** no page shows the review
- **WHEN** the comments are older than five minutes
- **THEN** the server does not fetch them

#### Scenario: Back to the tab

- **GIVEN** the comments are six minutes old
- **WHEN** the developer comes back to the page
- **THEN** the page fetches them at once

#### Scenario: New local commit

- **WHEN** a new local commit lands on the branch
- **THEN** Azure DevOps is not called and the threads already fetched are moved to the new lines
