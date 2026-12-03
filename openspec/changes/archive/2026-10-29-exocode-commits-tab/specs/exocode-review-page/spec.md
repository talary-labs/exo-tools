## MODIFIED Requirements

### Requirement: Tabs

The page SHALL show tabs under the header in this order: Changed Files, Whole Repo, Commits, Conversation when the review has drafts, sent comments, agent replies or explanations, and Pull Request when the branch has a pull request or kept comments from one. Each count on a tab SHALL say on hover what it counts. The open file SHALL stay the same when the developer moves between tabs.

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

#### Scenario: Agent sent only links

- **GIVEN** the agent replied in two threads and made no explanations
- **WHEN** the page loads
- **THEN** the Conversation tab is shown

#### Scenario: Agent only explained code

- **GIVEN** the agent made one explanation and there are no threads
- **WHEN** the page loads
- **THEN** the Conversation tab is shown with a count of 1

## ADDED Requirements

### Requirement: Commits tab

The Commits tab SHALL list the branch's commits since the base, newest first. Each row SHALL show the short commit
id, the subject, the author, how long ago it was made (the full date and time on hover) and how many files it
changed. In working tree mode with uncommitted changes, the first row SHALL be "Not committed" with its number of
files.

#### Scenario: The list

- **GIVEN** the branch has three commits since the base
- **WHEN** the developer opens the Commits tab
- **THEN** it lists the three commits, newest first, each with its short id, subject, author, age and file count

#### Scenario: Not committed

- **GIVEN** the page shows the working tree and two files are not committed
- **WHEN** the developer opens the Commits tab
- **THEN** the first row is "Not committed" with "2 files"

### Requirement: New commits are marked

Commits made since the developer last opened the Commits tab SHALL be marked new, and the marks SHALL stay while the
developer looks. The list SHALL follow the branch live.

#### Scenario: New commits

- **GIVEN** the developer opened the Commits tab when the branch had three commits
- **WHEN** the agent makes two more commits and the developer opens the tab again
- **THEN** the two newest commits are marked new and the older three are not

#### Scenario: Live

- **GIVEN** the developer has the Commits tab open
- **WHEN** the agent commits
- **THEN** the new commit appears at the top, marked new, without a reload

### Requirement: One commit's changes

Choosing a commit SHALL show only the changes of that commit, each file as a diff against the commit before it, with
a way back to all commits. "Not committed" SHALL show the changes not yet committed, against the branch tip. The page
address SHALL keep the tab and the chosen commit, so a reload shows the same commit.

#### Scenario: One commit

- **GIVEN** a commit changed one file of the five the branch changes
- **WHEN** the developer chooses that commit
- **THEN** the page shows the diff of that one file, as the commit changed it

#### Scenario: Reload

- **GIVEN** the developer chose a commit
- **WHEN** they reload the page
- **THEN** the Commits tab opens on the same commit

### Requirement: Threads in a commit view

In a commit view, a file SHALL show its threads only when the commit's version of the file is the version the review
shows. New comments and viewed ticks SHALL stay on Changed Files.

#### Scenario: Threads on older code

- **GIVEN** a thread on a file that a later commit changed again
- **WHEN** the developer views the older commit
- **THEN** that file shows no threads, so none sits on the wrong line
