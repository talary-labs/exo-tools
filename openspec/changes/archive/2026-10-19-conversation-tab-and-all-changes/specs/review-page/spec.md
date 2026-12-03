## RENAMED Requirements

- FROM: `### Requirement: One file at a time`
- TO: `### Requirement: File view`

## MODIFIED Requirements

### Requirement: File view

The page SHALL show one file at a time, or every changed file one after the other when the developer opens All changes. A changed file is shown as a diff; an unchanged file is shown as read-only code.

#### Scenario: Opening a changed file

- **WHEN** the developer selects a changed file in the tree
- **THEN** the file's diff is shown with syntax colours

#### Scenario: Diff layout

- **WHEN** the developer switches between side-by-side and inline
- **THEN** the diff is redrawn in that layout
- **AND** the choice is remembered for the next file and the next visit

#### Scenario: Opening an unchanged file

- **GIVEN** the tree shows the whole repo
- **WHEN** the developer selects an unchanged file
- **THEN** the file is shown as read-only code with syntax colours and no diff

#### Scenario: First file

- **WHEN** the page loads for a review with changed files
- **THEN** the first changed file in tree order is shown

#### Scenario: Selected file is in the address

- **GIVEN** the developer has `src/a.cs` open
- **WHEN** the developer reloads the page
- **THEN** `src/a.cs` is open again

#### Scenario: Large and binary files

- **WHEN** the developer selects a large file
- **THEN** the page shows its size and a button to load it
- **AND** for a binary file the page says that the file is binary

### Requirement: Tabs

The page SHALL show tabs under the header in this order: Changed Files, Whole Repo, Conversation when the review has drafts, sent comments, agent replies or agent notes, and Pull Request when the branch has a pull request or kept comments from one. Each count on a tab SHALL say on hover what it counts. The open file SHALL stay the same when the developer moves between tabs.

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

- **GIVEN** the agent replied in two threads and made no notes
- **WHEN** the page loads
- **THEN** the Conversation tab is shown

### Requirement: Send and finish controls

The page SHALL show a "Send to agent (N)" button, where N is the number of drafts in the whole review, and a "Finish review" button, in the header so they are always reachable. A finished review SHALL show a "Reopen review" button in place of "Finish review".

#### Scenario: Draft count

- **GIVEN** 2 drafts in `src/a.cs` and 1 draft in `src/b.cs`
- **WHEN** the developer has `src/b.cs` open
- **THEN** the header shows "Send to agent (3)"

#### Scenario: Finished review

- **GIVEN** the developer finished the review at commit `47be001`
- **WHEN** the page is shown
- **THEN** the header shows that the review was finished at `47be001`
- **AND** it shows "Reopen review"

### Requirement: Theme switch

The page SHALL offer a Theme list with System and six named themes: GitHub Light, GitHub Dark, VS Code Light, VS Code Dark, Azure DevOps Light and Azure DevOps Dark. A named theme SHALL apply to the whole page, the diff and read-only code, whatever the operating system's setting. System SHALL show GitHub Light on a light operating system and VS Code Dark on a dark one, and change with it. A theme chosen before the themes had these names SHALL still load.

#### Scenario: Choosing dark on a light system

- **GIVEN** the operating system uses a light theme
- **WHEN** the developer picks GitHub Dark from the Theme list
- **THEN** the page, the diff and read-only code show GitHub's dark colours at once

#### Scenario: System follows the operating system

- **GIVEN** the developer chose System
- **WHEN** the operating system switches from light to dark
- **THEN** the page switches from GitHub Light to VS Code Dark without a reload

#### Scenario: Azure DevOps colours

- **WHEN** the developer picks Azure DevOps Light
- **THEN** the page shows the colours of Azure DevOps in its light theme

#### Scenario: Choice from before the named themes

- **GIVEN** the developer chose Dark before the themes had these names
- **WHEN** the page loads
- **THEN** it shows VS Code Dark and the Theme list shows VS Code Dark

## ADDED Requirements

### Requirement: Conversation tab

The Conversation tab SHALL list, in this order: Drafts, the comments not yet sent, with a "Send to agent (N)" button; With the agent, open threads where the developer's sent comment is last; Waiting for you, open threads where the agent's reply is last; Done, resolved threads with an agent reply; and Notes, the agent's notes. Each item SHALL show its file, its lines and its last comment, and SHALL open its lines when picked.

#### Scenario: Drafts before sending

- **GIVEN** 2 drafts in `src/a.cs` and 1 draft in `src/b.cs`
- **WHEN** the developer opens the Conversation tab
- **THEN** the Drafts section lists the 3 drafts with "Send to agent (3)"
- **AND** pressing it sends the 3 drafts as one batch

#### Scenario: Sent, not yet answered

- **GIVEN** the developer saved a draft on `src/a.cs` and pressed "Send to agent (1)"
- **WHEN** the agent has not replied yet
- **THEN** the Conversation tab is still shown
- **AND** the thread is listed under "With the agent"

#### Scenario: Agent answered

- **GIVEN** the agent replied to a comment on `src/a.cs` lines 10 to 12 and left the thread open
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed under "Waiting for you" with the agent's reply
- **AND** picking it opens `src/a.cs` at lines 10 to 12

#### Scenario: Agent resolved

- **GIVEN** the agent fixed a comment and resolved its thread
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed under "Done"

#### Scenario: Azure DevOps thread

- **GIVEN** the agent replied in an Azure DevOps thread
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed with the Azure DevOps mark

### Requirement: All changes view

The Changed Files tree SHALL start with an "All changes" node. Opening it SHALL show every changed file's diff one after the other in tree order, each under its own file header with its threads and comment controls. Each file SHALL sit in its own bordered box, with a gap before the next file. A file's content SHALL load when its diff comes near the screen.

#### Scenario: Reading the whole branch

- **GIVEN** a branch with 3 changed files
- **WHEN** the developer opens "All changes"
- **THEN** the 3 diffs are shown one after the other in tree order
- **AND** each diff is in its own box, so the developer can see where one file ends and the next starts

#### Scenario: Commenting in the long view

- **GIVEN** the developer is in "All changes"
- **WHEN** they comment on a line of the second file
- **THEN** the draft is saved on that file and line, as it is from the file's own view

#### Scenario: Jump to a file

- **GIVEN** the developer is in "All changes"
- **WHEN** they pick `src/b.cs` in the tree
- **THEN** only `src/b.cs` is shown

#### Scenario: Kept in the address

- **GIVEN** the developer has "All changes" open
- **WHEN** they reload the page
- **THEN** "All changes" is open again

#### Scenario: Many files

- **GIVEN** a branch with 400 changed files
- **WHEN** the developer opens "All changes"
- **THEN** the page loads only the diffs near the screen and stays responsive while scrolling

### Requirement: Markdown preview

A Markdown file SHALL have a "Preview" control that shows the branch side of the file as rendered text in place of its lines. Turning it off SHALL show the lines again, so the developer can comment on them.

#### Scenario: Previewing

- **GIVEN** a changed `README.md`
- **WHEN** the developer presses "Preview"
- **THEN** the file is shown as rendered text with its headings, lists and tables

#### Scenario: Other files

- **WHEN** the developer opens `src/a.cs`
- **THEN** there is no "Preview" control

#### Scenario: Pointer to a previewed file

- **GIVEN** the developer is previewing `README.md`
- **WHEN** they open a pointer link to lines of `README.md`
- **THEN** the lines are shown and highlighted

### Requirement: Markdown as Azure DevOps shows it

Comments, agent notes, the pull request description and the Markdown preview SHALL render Markdown with GitHub's rules, as Azure DevOps does in pull requests: tables, task lists, strikethrough and bare links. Raw HTML SHALL NOT be rendered.

#### Scenario: Table in a comment

- **WHEN** a comment holds a Markdown table
- **THEN** the page shows it as a table

#### Scenario: Raw HTML

- **WHEN** a comment holds `<script>` or other HTML
- **THEN** the HTML is not rendered

### Requirement: Unsaved comments are kept

Text typed in a comment or reply editor and not yet saved as a draft SHALL stay in its editor while the developer opens other files, tabs or the All changes view, and after the page reloads in the same browser tab. The file tree SHALL mark each file that holds such text, apart from the draft marker, and the Comments filter SHALL keep those files. Saving or cancelling SHALL forget the text.

#### Scenario: Browsing away and back

- **GIVEN** the developer typed a new comment on `src/a.cs` line 2 and did not save it
- **WHEN** they open `src/b.cs` and then `src/a.cs` again
- **THEN** the editor on line 2 shows the text they typed

#### Scenario: Tree marker

- **GIVEN** an unsaved comment on `src/a.cs`
- **WHEN** the developer looks at the file tree
- **THEN** `src/a.cs` shows a marker that says "Has an unsaved comment"

#### Scenario: Comments filter

- **GIVEN** an unsaved comment on `src/a.cs` and no other comments
- **WHEN** the developer shows only files with comments
- **THEN** the tree lists `src/a.cs`

#### Scenario: Saved or cancelled

- **GIVEN** an unsaved comment on `src/a.cs`
- **WHEN** the developer saves it as a draft or cancels it
- **THEN** the unsaved marker goes away and the text is not offered again
