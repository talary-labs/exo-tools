## ADDED Requirements

### Requirement: Tabs

The page SHALL show tabs under the header: Pull Request when the branch has a pull request or kept comments from one, Changed Files, Whole Repo, and Agent Notes when the agent made notes in this session. The open file SHALL stay the same when the developer moves between tabs.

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

### Requirement: Send and finish controls

The page SHALL show a "Send to agent (N)" button, where N is the number of drafts in the whole review, and a "Finish review" button, in the header so they are always reachable.

#### Scenario: Draft count

- **GIVEN** 2 drafts in `src/a.cs` and 1 draft in `src/b.cs`
- **WHEN** the developer has `src/b.cs` open
- **THEN** the header shows "Send to agent (3)"

#### Scenario: Finished review

- **GIVEN** the developer finished the review at commit `47be001`
- **WHEN** the page is shown
- **THEN** the header shows that the review was finished at `47be001`

### Requirement: Resizable file list

The developer SHALL be able to drag the border between the file list and the code to resize the list, resize it with the arrow keys, reset it with a double-click, and hide the list and show it again. The page SHALL remember the width and whether the list is hidden.

#### Scenario: Drag the border

- **WHEN** the developer drags the border 200 pixels to the right
- **THEN** the file list is 200 pixels wider, and stays that wide after a reload

#### Scenario: Hide the list

- **WHEN** the developer hides the file list
- **THEN** the code uses the full width, and a button brings the list back with its width, open folders and filter

### Requirement: Control hints

The mode switch, Send to agent, Finish review and the pull request refresh SHALL each explain what they do when the developer holds the mouse over them.

#### Scenario: Hover

- **WHEN** the developer holds the mouse over "Finish review"
- **THEN** a tooltip says that the review ends, drafts are sent with it, and the agent closes the review and sums up

## MODIFIED Requirements

### Requirement: Review header

The header SHALL have two rows. The first row SHALL show the repo name, which opens the repo's web page in a new window when the repo's remote has one, and the actions. The second row SHALL show the pull request state, the branch being reviewed, the base it is compared with, the mode switch, and how many changed files are ticked as viewed. The browser tab title SHALL name the repo and the branch. The header SHALL NOT show the merge base.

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

### Requirement: Folder tree

The page SHALL show the files in a folder tree that the developer can expand and collapse, as in the Azure DevOps and GitHub pull request file views.

#### Scenario: Changed files only

- **WHEN** the page loads
- **THEN** the tree shows only changed files and the folders that hold them
- **AND** each changed file shows its kind of change (added, modified, deleted or renamed)

#### Scenario: Single-child folders are joined

- **GIVEN** changed files only under `src/Orders/Handlers`, with no other files in `src` or `src/Orders`
- **WHEN** the tree is shown
- **THEN** the folders appear as one row `src/Orders/Handlers`

#### Scenario: Whole repo

- **WHEN** the developer opens the Whole Repo tab
- **THEN** every file in the branch is shown
- **AND** changed files and the folders that hold them are marked so they stand out

#### Scenario: Filter

- **WHEN** the developer types `Handler` in the filter box
- **THEN** the tree shows only files whose path contains `Handler`, ignoring case

#### Scenario: Folder progress

- **GIVEN** a folder with 4 changed files, 1 of them ticked as viewed
- **WHEN** the tree is shown
- **THEN** the folder shows `1/4`

### Requirement: Comment counts in the tree

The page SHALL show, next to each file in the tree, separate counts for the agent's notes and replies, the developer's own open threads, and open pull request comments, each with its own icon, and SHALL mark files that hold drafts.

#### Scenario: File with threads

- **GIVEN** `src/a.cs` has 3 of the developer's threads, 1 of them resolved, and one draft
- **WHEN** the tree is shown
- **THEN** `src/a.cs` shows 2 open threads of the developer's and a draft marker

#### Scenario: Three kinds on one file

- **GIVEN** a file has an agent note, one open thread of the developer's and one open pull request comment
- **THEN** its row shows the agent mark, the developer mark and the pull request speech bubble, each with a count of 1

### Requirement: Closed review

The page SHALL show a "Review closed" state when the agent closes the review, and SHALL then disable writing, editing, sending and finishing. Reading the diff and threads SHALL still work. After a finish, the page SHALL say the review was finished and closed.

#### Scenario: Agent closes the review

- **GIVEN** the page is open with a draft being typed
- **WHEN** the agent closes the review
- **THEN** the page shows "Review closed" and the comment controls are disabled
- **AND** the files and threads can still be read

#### Scenario: Closed after a finish

- **GIVEN** the developer finished the review
- **WHEN** the agent closes it
- **THEN** the page says the review was finished and closed and that the tab can be closed

### Requirement: Remembered page settings

The page SHALL remember the theme, the diff layout, the file list width and whether the file list is hidden, in that browser across reloads and across restarts of BranchView.

#### Scenario: Restart keeps the settings

- **GIVEN** the developer chose Dark and inline diffs
- **WHEN** BranchView stops, starts again on a new port, and the developer opens a review
- **THEN** the page opens in Dark with inline diffs

#### Scenario: Storage blocked

- **GIVEN** the browser blocks the page from storing settings
- **WHEN** the developer changes the theme
- **THEN** the theme changes for this page and the page keeps working

### Requirement: Taken-over review

The page of a review that another session took over SHALL say that the review moved to another session, and SHALL turn off commenting, sending and finishing. Files and threads stay readable.

#### Scenario: Page of the old session

- **GIVEN** the developer has the first session's review page open
- **WHEN** a second session takes the review over
- **THEN** within a few seconds the page says the review moved to another session and commenting is turned off

## REMOVED Requirements

### Requirement: Send and approve controls

**Reason**: Finish review replaces Approve.

**Migration**: See "Send and finish controls".
