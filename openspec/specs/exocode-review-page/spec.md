# exocode-review-page Specification

## Purpose
Lets the developer review a branch in the browser: see what changed, read and tick files, read and write threads, follow the agent's explanations and pointers, send comments to the agent and finish the review.

## Requirements

### Requirement: Review header

The header SHALL have two rows. The first row SHALL be the frame every tool shares: the ExoCode icon and name, the
drop-down of the session's reviews, a session summary, the theme list, the agent status, Send to agent, and then
ExoCode's own Quick start and Finish review buttons. The second row SHALL show the repo name as its web host names it,
else as its main folder is named, the pull request state, the branch, the base, the mode switch and how many changed
files are ticked as viewed. The repo name, the branch and a remote base SHALL open their web pages in a new window when
the host is known. The tab title SHALL name the repo and the branch.

#### Scenario: Header content

- **GIVEN** a review of `feature/x` against `main` with 12 changed files, 5 of them ticked, and an open pull request
- **WHEN** the page loads
- **THEN** the second row shows the repo name, a green "Open" badge with a link to the pull request, `feature/x`,
  `main` and `5 / 12 viewed`

#### Scenario: No pull request

- **WHEN** the branch has no pull request
- **THEN** the second row shows a grey "No PR" badge

#### Scenario: Warnings

- **GIVEN** a review in committed mode with a possibly stale base and 3 files with uncommitted changes
- **WHEN** the page loads
- **THEN** the page shows a stale base warning and a warning that 3 uncommitted files are not in the review, with a link that switches to the working tree to see all files

#### Scenario: Linked worktree on Azure DevOps

- **GIVEN** a review of `feature/x` in a linked worktree folder named `feature-x`, of the Azure DevOps repo `Shop.Api`, with an open pull request
- **WHEN** the page loads
- **THEN** the header names the repo `Shop.Api`, and the pull request link starts with the Azure DevOps mark
- **AND** `feature/x` and `main` open their branch pages on Azure DevOps in a new window

#### Scenario: Base only on this machine

- **GIVEN** a review against a base branch that has no remote copy
- **WHEN** the page loads
- **THEN** the base name is not a link

#### Scenario: Session summary

- **GIVEN** the session has two reviews open and one of them needs the developer
- **WHEN** the page loads
- **THEN** the first row says the session has 2 reviews and 1 needs you

### Requirement: Browser tab

The browser tab SHALL show the ExoCode icon and a title that names the repo and the branch. When the repo name has more than one dot, the title SHALL keep only the part from the second-to-last dot on, so many open tabs stay easy to tell apart.

#### Scenario: Long repo name

- **GIVEN** a review of `feature/x` in the repo Contoso.Cargo.KitSetup.Portal
- **WHEN** the page loads
- **THEN** the tab title is `KitSetup.Portal · feature/x`

#### Scenario: Repo name with one dot

- **GIVEN** a review of `feature/x` in the repo Acme.tagging
- **WHEN** the page loads
- **THEN** the tab title is `Acme.tagging · feature/x`

### Requirement: File filter

The filter box SHALL keep the files whose path contains the typed text, ignoring case. When the text is only letters and digits with a capital after its first character, the filter SHALL match the letters against word starts in the file name without its extension, as JetBrains Go to File does: the first letter SHALL start a word, and each next letter SHALL either follow the one before or start a later word, ignoring case. It SHALL also keep the paths that contain the text in the same case.

#### Scenario: Part of the path

- **WHEN** the developer types `handler` in the filter box
- **THEN** the tree shows only files whose path contains `handler` in any case, `src/Handlers/Cache.cs` included

#### Scenario: Capitals match word starts

- **GIVEN** the files `CreateOrderHandler.cs`, `RefundCreatedHandler.cs` and `Cache.cs`
- **WHEN** the developer types `CH` in the filter box
- **THEN** the tree shows `CreateOrderHandler.cs` and `RefundCreatedHandler.cs`, and not `Cache.cs`

#### Scenario: Letters after a capital narrow the word

- **GIVEN** the files `CreateOrderHandler.cs` and `RefundCreatedHandler.cs`
- **WHEN** the developer types `CrOH` in the filter box
- **THEN** the tree shows only `CreateOrderHandler.cs`

#### Scenario: Digits are words

- **GIVEN** the file `Order2Handler.cs`
- **WHEN** the developer types `O2H` in the filter box
- **THEN** the tree shows `Order2Handler.cs`

#### Scenario: Capitals typed as the exact text

- **GIVEN** the files `README.md` and `src/OrderService/Api.cs`
- **WHEN** the developer types `README` or `OrderService` in the filter box
- **THEN** the tree shows the file whose path contains that text in the same case

#### Scenario: Text in capitals

- **GIVEN** the files `src/Alpha.cs`, `src/HttpClient.cs` and `src/Cache.cs`
- **WHEN** the developer types `ALPHA` in the filter box
- **THEN** the tree shows `src/Alpha.cs`, as each letter follows the one before
- **AND** typing `HTTP` shows `src/HttpClient.cs`
- **AND** typing `CH` does not show `src/Cache.cs`, as no word of `Cache` starts with `h`

#### Scenario: Folders do not match the capitals

- **GIVEN** the file `Create/Handler.cs`
- **WHEN** the developer types `CH` in the filter box
- **THEN** the tree does not show it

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

#### Scenario: Folder progress

- **GIVEN** a folder with 4 changed files, 1 of them ticked as viewed
- **WHEN** the tree is shown
- **THEN** the folder shows `1/4`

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
- **AND** for a binary file that is not an image the page says that the file is binary

### Requirement: Viewed ticks

The page SHALL let the developer tick each changed file as viewed. A tick SHALL be kept until the content of that file on the branch changes.

#### Scenario: Ticking a file

- **WHEN** the developer ticks `src/a.cs` as viewed
- **THEN** the tree and the header count show the tick
- **AND** the tick is still there after the page is closed and the review is opened again

#### Scenario: File changes after it was ticked

- **GIVEN** `src/a.cs` is ticked as viewed
- **WHEN** a new commit on the branch changes `src/a.cs`
- **THEN** the tick on `src/a.cs` is cleared

#### Scenario: Other files keep their ticks

- **GIVEN** `src/a.cs` and `src/b.cs` are ticked as viewed
- **WHEN** a new commit on the branch changes only `src/a.cs`
- **THEN** `src/b.cs` is still ticked

### Requirement: Live refresh

The page SHALL update by itself when the reviewed branch gets new commits.

#### Scenario: New commit lands

- **GIVEN** the page is open
- **WHEN** a new commit lands on the reviewed branch
- **THEN** the header, tree and open file update within 5 seconds without a page reload
- **AND** the developer stays on the same file if it still exists

#### Scenario: Open file was removed

- **GIVEN** the developer has `src/a.cs` open
- **WHEN** a new commit makes `src/a.cs` no longer changed
- **THEN** the page shows the first changed file instead

### Requirement: Threads in the diff

The page SHALL show each thread in the open file directly under the last line it refers to, on the side it refers to, with the commented lines highlighted. Outdated threads of the open file SHALL be listed above the diff with the code they were written on.

#### Scenario: Thread on a range

- **GIVEN** a thread on lines 40 to 45 of the branch side of `src/a.cs`
- **WHEN** the developer opens `src/a.cs`
- **THEN** lines 40 to 45 are highlighted and the thread is shown under line 45 on the branch side

#### Scenario: Thread in a folded part of the diff

- **GIVEN** a thread on a line that the diff hides as unchanged context
- **WHEN** the developer opens the file
- **THEN** the hidden lines around the thread are expanded so the thread is visible

#### Scenario: Outdated thread

- **GIVEN** an outdated thread on `src/a.cs`
- **WHEN** the developer opens `src/a.cs`
- **THEN** the thread is listed above the diff, marked outdated, with the lines and code it was written on

### Requirement: Comment counts in the tree

The page SHALL show, next to each file in the tree, separate counts for the agent's explanation steps and replies, the developer's own open threads, and open pull request comments, each with its own icon, and SHALL mark files that hold drafts.

#### Scenario: File with threads

- **GIVEN** `src/a.cs` has 3 of the developer's threads, 1 of them resolved, and one draft
- **WHEN** the tree is shown
- **THEN** `src/a.cs` shows 2 open threads of the developer's and a draft marker

#### Scenario: Three kinds on one file

- **GIVEN** a file has an explanation step, one open thread of the developer's and one open pull request comment
- **THEN** its row shows the agent mark, the developer mark and the pull request speech bubble, each with a count of 1

### Requirement: Agent activity

The page SHALL show the agent status that every tool shares: Agent is waiting, Agent is working, Sent, not taken yet,
Agent is not waiting, or Review closed. Clicking the status SHALL open the panel that explains each value. The agent
SHALL count as waiting for the review while it blocks on a wait for feedback or while its watch command runs.

#### Scenario: Agent waiting

- **WHEN** the agent starts waiting for feedback
- **THEN** the header says "Agent is waiting"

#### Scenario: Agent waiting through the watch command

- **WHEN** the agent runs the watch command for the review in the background
- **THEN** the header says "Agent is waiting"

#### Scenario: Agent picked up the batch

- **GIVEN** the developer sent a batch
- **WHEN** the agent receives it
- **THEN** the header says "Agent is working"

#### Scenario: Taken over

- **WHEN** another session takes over the review
- **THEN** the header says "Review closed"

### Requirement: Live thread updates

The page SHALL update its threads without a reload when the agent replies, a thread is resolved or reopened, or new commits move or outdate threads, and SHALL keep any comment the developer is typing.

#### Scenario: Agent reply arrives while typing

- **GIVEN** the developer is typing a reply in one thread
- **WHEN** the agent replies in another thread
- **THEN** the agent's reply appears within 2 seconds
- **AND** the text the developer is typing is kept

#### Scenario: Commit moves a thread

- **GIVEN** a thread on line 40 of the open file
- **WHEN** a new commit inserts 2 lines above line 40
- **THEN** the thread is shown at line 42 without a reload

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

### Requirement: Lost connection

The page SHALL show a banner when it loses its connection to the tool, and SHALL reload the review when the connection comes back.

#### Scenario: Tool stopped

- **WHEN** the tool process stops while the page is open
- **THEN** the page shows a banner saying ExoCode is not running

### Requirement: Mode switch

The page SHALL show whether the review is of the working tree or of committed code, and SHALL let the developer switch between the two when the branch is checked out. The Working tree choice SHALL show a folder icon and the Committed choice a branch icon.

#### Scenario: Switching to committed code

- **GIVEN** a working tree review with uncommitted edits
- **WHEN** the developer switches to committed code
- **THEN** the tree and the open file show only committed content
- **AND** the switch is kept for this review when the page is reloaded

#### Scenario: Switch not offered

- **GIVEN** a review of a branch that is not checked out
- **WHEN** the page loads
- **THEN** the page shows committed code and the switch is disabled with the reason

#### Scenario: Uncommitted marker

- **GIVEN** a working tree review
- **WHEN** a changed file has uncommitted edits
- **THEN** the tree marks that file as uncommitted

### Requirement: Live updates on save

The page SHALL update by itself when files in the working tree change, in working tree mode.

#### Scenario: Agent saves a file

- **GIVEN** the page is open in working tree mode
- **WHEN** the agent saves a change to `src/a.cs`
- **THEN** the tree and, if it is open, the diff of `src/a.cs` update within 3 seconds without a page reload
- **AND** the developer stays on the same file and scroll position when the file still exists

#### Scenario: Many saves in a row

- **GIVEN** the page is open in working tree mode
- **WHEN** 50 files are saved within one second
- **THEN** the page updates once after the burst, not 50 times

### Requirement: Large branches stay quick

The page SHALL open a review of 2,000 changed files in under 2 seconds on a typical developer machine once ExoCode has listed the changed files, and SHALL scroll and filter the tree without visible delay.

#### Scenario: Many files

- **GIVEN** a branch with 2,000 changed files
- **WHEN** the developer opens the review
- **THEN** the tree and the first file are shown within 2 seconds
- **AND** scrolling the tree from top to bottom does not stall

#### Scenario: Filter on many files

- **GIVEN** a review of 2,000 changed files
- **WHEN** the developer types in the filter box
- **THEN** the tree updates after each key without visible delay

### Requirement: File content loads when needed

The page SHALL load a file's content only when the developer opens that file, and SHALL load the next file in tree order in the background so `j` is instant.

#### Scenario: Opening a review

- **GIVEN** a review of 300 changed files
- **WHEN** the page loads
- **THEN** only the first file's content is loaded

#### Scenario: Next file is ready

- **GIVEN** the developer has `src/a.cs` open and `src/b.cs` is next in the tree
- **WHEN** the developer presses `j`
- **THEN** `src/b.cs` shows without a loading state

### Requirement: Long diffs stay usable

The page SHALL show a diff of up to 5,000 lines without freezing the page, and SHALL show the diff before syntax colours are applied when colouring would delay it.

#### Scenario: Long diff

- **GIVEN** a changed file with a 4,000 line diff
- **WHEN** the developer opens it
- **THEN** the diff text is readable within 1 second
- **AND** syntax colours appear without blocking scrolling

### Requirement: Opening the page from a pointer

The page SHALL handle a pointer link whether the review page is already open or not, and SHALL bring the existing tab to the pointed lines when the browser reuses it.

#### Scenario: Page already open in another tab

- **GIVEN** the review page is open in one tab
- **WHEN** the developer opens a pointer link, which opens a second tab
- **THEN** the second tab shows the pointed lines with all review features working

#### Scenario: Browser has not opened the review yet

- **GIVEN** the browser has not opened the review link the agent gave since ExoCode started
- **WHEN** the developer opens a pointer link
- **THEN** the page says to open the review from the agent's review link first, and shows no review data

#### Scenario: Highlight clears

- **GIVEN** the page shows a highlighted range from a pointer link
- **WHEN** the developer clicks elsewhere in the diff or opens another file
- **THEN** the highlight closes and the address no longer carries the pointer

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

### Requirement: Remembered page settings

The page SHALL remember the theme, the diff layout, whether long lines wrap, the file list width and whether the file list is hidden, in that browser across reloads and across restarts of ExoCode.

#### Scenario: Restart keeps the settings

- **GIVEN** the developer chose Dark and inline diffs
- **WHEN** ExoCode stops and starts again, and the developer opens a review
- **THEN** the page opens in Dark with inline diffs

#### Scenario: Storage blocked

- **GIVEN** the browser blocks the page from storing settings
- **WHEN** the developer changes the theme
- **THEN** the theme changes for this page and the page keeps working

### Requirement: Helm template colours

The page SHALL show Helm template files with YAML colours and with template expressions (`{{ ... }}`) in colours of their own, in the diff and in read-only code. A file SHALL count as a Helm template when it is a `.tpl` file, or a `.yaml`, `.yml` or `.txt` file inside a `templates` folder.

#### Scenario: Template expression in a changed manifest

- **WHEN** the developer opens a diff of `charts/api/templates/deployment.yaml` with the line `replicas: {{ .Values.replicaCount }}`
- **THEN** `replicas` has the YAML key colour and `.Values.replicaCount` has a template colour

#### Scenario: Helper file

- **WHEN** the developer opens `charts/api/templates/_helpers.tpl`
- **THEN** `define`, `include` and the strings in the template expressions have colours

#### Scenario: YAML outside templates

- **WHEN** the developer opens `charts/api/values.yaml`
- **THEN** it is shown with plain YAML colours

### Requirement: Taken-over review

The page of a review that another session took over SHALL say that the review moved to another session, and SHALL turn off commenting, sending and finishing. Files and threads stay readable.

#### Scenario: Page of the old session

- **GIVEN** the developer has the first session's review page open
- **WHEN** a second session takes the review over
- **THEN** within a few seconds the page says the review moved to another session and commenting is turned off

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

### Requirement: Only files with comments

The file list on Changed Files and Whole Repo SHALL have a "Comments" checkbox, marked with the comment icon, that shows only the files with active comments: open threads of the developer or the agent, explanation steps, open pull request comments, drafts and unsaved comments. Resolved and closed comments SHALL NOT count. It SHALL work together with the name filter.

#### Scenario: Narrow to commented files

- **GIVEN** five changed files: one with an open thread, one with an open pull request comment, one with an explanation step, one with only a resolved thread and one with only a closed pull request comment
- **WHEN** the developer ticks "Comments"
- **THEN** the file list shows the first three files and not the last two

### Requirement: Find in files

The file list on Changed Files and Whole Repo SHALL have a "Find in files" checkbox, marked with the search icon, beside "Comments". While it is ticked and the filter holds at least two characters, the list SHALL also show the files whose content holds the filter text, in any case: the branch tip's content in a committed review, and the working tree's content, untracked files included, in a working tree review. A line under the checkboxes SHALL say that the search runs, how many files in the whole repo hold the text, or why the search failed. The search SHALL run again when the filter text or the review's content changes. It SHALL work together with "Comments".

#### Scenario: Files that hold the text

- **GIVEN** `src/b.cs` holds "retry" and no path holds it but `docs/retry.md`
- **WHEN** the developer types "Retry" in the filter and ticks "Find in files"
- **THEN** the file list shows `docs/retry.md` and `src/b.cs`

#### Scenario: Text too short

- **GIVEN** "Find in files" is ticked
- **WHEN** the developer types one character in the filter
- **THEN** no search runs and the line under the checkboxes asks for at least two characters

#### Scenario: Uncommitted text

- **GIVEN** a working tree review and an uncommitted change that adds "retry" to `src/a.cs`
- **WHEN** the developer searches for "retry"
- **THEN** the file list shows `src/a.cs`

### Requirement: Conversation tab

The Conversation tab SHALL list, in this order: Explanations, newest first; Drafts, the comments not yet sent, with a "Send to agent (N)" button; With the agent, open threads where the developer's sent comment is last; Waiting for you, open threads where the agent's reply is last; and Done, resolved threads with an agent reply. Each thread item SHALL show its file and lines, which open the lines when picked, and the whole thread with the same controls as in the diff.

#### Scenario: Explanation card

- **GIVEN** the agent explained "How retries work" in 2 steps
- **WHEN** the developer opens the Conversation tab
- **THEN** the Explanations section shows a card with the title, the summary, and each step's file and lines, code and note
- **AND** picking a step opens its lines

#### Scenario: Dismiss from the card

- **GIVEN** the Conversation tab shows an explanation
- **WHEN** the developer presses Dismiss on its card
- **THEN** the card is gone and its step notes are gone from the diff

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

#### Scenario: Same controls as in the diff

- **GIVEN** a draft and an open thread the agent replied in
- **WHEN** the developer opens the Conversation tab
- **THEN** the draft has Edit and Delete, and the agent's thread has Reply and Resolve, as they have in the diff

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

A Markdown file SHALL have a "Preview" control that shows the branch side of the file as rendered text in place of its lines. Turning it off SHALL show the lines again.

#### Scenario: Previewing

- **GIVEN** a changed `README.md`
- **WHEN** the developer presses "Preview"
- **THEN** the file is shown as rendered text with its headings, lists and tables

#### Scenario: Other files

- **WHEN** the developer opens `src/a.cs`
- **THEN** there is no "Preview" control
- **AND** an SVG file has one, described under Images shown as pictures

#### Scenario: Pointer to a previewed file

- **GIVEN** the developer is previewing `README.md`
- **WHEN** they open a pointer link to lines of `README.md`
- **THEN** the lines are shown and highlighted

### Requirement: Images shown as pictures

A PNG, JPEG, GIF, WebP, BMP, ICO, AVIF or SVG file SHALL be shown as pictures: a changed image before and after side by side, an added image as the new picture only, and a deleted image as the old picture only. Each picture SHALL show its width and height in pixels. An SVG SHALL show its lines first, and its "Preview" control SHALL show the pictures in place of the lines. A picture SHALL never run an SVG's scripts. An image over 10 MB SHALL not be shown.

#### Scenario: Changed image

- **GIVEN** the branch changes `img/logo.png`
- **WHEN** the developer opens it
- **THEN** the page shows the picture before the change and the picture after it, side by side

#### Scenario: SVG preview

- **GIVEN** the branch changes `img/logo.svg`
- **WHEN** the developer opens it and presses "Preview"
- **THEN** the page shows the pictures before and after the change in place of the lines

#### Scenario: SVG with a script

- **GIVEN** an SVG on the branch holds a script
- **WHEN** the developer previews it, or opens its picture on its own in a browser tab
- **THEN** the script does not run

### Requirement: Markdown as Azure DevOps shows it

Comments, explanations, the pull request description and the Markdown preview SHALL render Markdown with GitHub's rules, as Azure DevOps does in pull requests: tables, task lists, strikethrough and bare links. Raw HTML SHALL NOT be rendered.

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

### Requirement: Explanation steps in the diff

Each step of an explanation SHALL show under its last line in the diff and the code view, in the file's own view and in All changes, marked as from the agent with the explanation's title, with a Reply button. A step answered by the developer SHALL show as its thread instead.

#### Scenario: Step under its lines

- **GIVEN** an explanation "How retries work" with a step on `src/a.cs` lines 40 to 52
- **WHEN** the developer opens `src/a.cs`
- **THEN** the step's note shows under line 52, marked "How retries work"

#### Scenario: Reply

- **GIVEN** a step's note shows under its lines
- **WHEN** the developer presses Reply, writes "Why three times?" and saves
- **THEN** a thread with the note and the draft takes the note's place

#### Scenario: Unsaved reply kept

- **GIVEN** the developer is typing a reply to a step
- **WHEN** they open another file and come back
- **THEN** the reply editor is open again with their text

### Requirement: Agent pointer bar

When the agent points at lines or explains code, the page SHALL show a bar under the header: "Agent points at `path:start-end`" with a Show button, or "Agent explained: title" with an Open button, and a close button. Show SHALL open the lines; Open SHALL open the explanation's card on the Conversation tab. The page SHALL NOT move until the developer presses one.

#### Scenario: Explanation arrives

- **GIVEN** the developer is reading `src/b.cs`
- **WHEN** the agent explains "How retries work"
- **THEN** the page shows "Agent explained: How retries work" with Open, and stays on `src/b.cs`
- **AND** pressing Open shows the card on the Conversation tab

#### Scenario: Close the bar

- **GIVEN** the bar shows a pointer
- **WHEN** the developer presses close
- **THEN** the bar is gone and the page has not moved

### Requirement: Quick start guide

The page SHALL offer a Quick start button, marked with a question mark icon, in its header. It SHALL open a short guide that says the developer works with ExoCode from the Claude chat, lists the main steps of a review in order, and shows the main page controls drawn as they look on the page, each with one line on what it does.

#### Scenario: Open the guide

- **WHEN** the developer clicks Quick start
- **THEN** a dialog shows the steps: open from the chat, comment, send to the agent, ask for an explanation, follow the agent, and finish
- **AND** it shows the Working tree and Committed buttons and the Whole Repo, Conversation and Pull Request tabs, each with what it does
- **AND** it lists the Conversation tab's sections: Explanations, Drafts, With the agent, Waiting for you and Done

#### Scenario: Close the guide

- **GIVEN** the guide is open
- **WHEN** the developer presses Esc
- **THEN** the guide closes

#### Scenario: Pictures do nothing

- **GIVEN** the guide is open
- **WHEN** the developer presses Tab
- **THEN** focus moves only between the guide's real controls, never to the pictures of page controls

### Requirement: Large diffs wait for a click

The page SHALL NOT show a diff whose longer side has more than 2,000 lines until the developer asks for it. It SHALL show the line count and a Load diff button instead. The choice SHALL last for that file until the page reloads.

#### Scenario: Large diff

- **GIVEN** a changed file whose branch side has 3,005 lines
- **WHEN** the developer opens it
- **THEN** the page shows "Large diff (3,005 lines)" and a Load diff button, and no diff

#### Scenario: Load diff

- **GIVEN** the large diff message for a file
- **WHEN** the developer clicks Load diff, opens another file and comes back
- **THEN** the diff shows both times without asking again

#### Scenario: All changes

- **GIVEN** the All changes view and a file with a large diff
- **WHEN** the file comes near the screen
- **THEN** it shows the large diff message in place of its diff

### Requirement: Long lines scroll sideways

Unless the developer turned on "Wrap", the diff SHALL keep each line on one row and scroll sideways when a line is wider than the view, in both layouts. In the side by side layout both sides SHALL scroll together. When a line is wider than its side, each side SHALL show a horizontal scroll bar that stays at the bottom of the view, even when the file is longer than the view; scrolling either bar SHALL move both sides. Line numbers and threads SHALL stay in place while the code scrolls.

#### Scenario: Long line

- **GIVEN** a diff with a line wider than the view
- **WHEN** the developer scrolls the diff sideways
- **THEN** the code moves and the line numbers and threads do not

#### Scenario: Scroll bars stay in view

- **GIVEN** a long file shown side by side, with a line wider than its side
- **WHEN** the developer looks at the top of the file
- **THEN** a horizontal scroll bar shows under each side at the bottom of the view, and dragging one moves both sides

#### Scenario: Selecting lines side by side

- **GIVEN** the side by side layout
- **WHEN** the developer drags over line numbers 4 to 8
- **THEN** lines 4 to 8 show the selection highlight and the new comment names lines 4 to 8

### Requirement: Explanation load errors are shown

The page SHALL tell the developer when the explanations cannot be loaded, and SHALL clear the message when they load again.

#### Scenario: Load fails

- **GIVEN** ExoCode fails to return the explanations
- **WHEN** the page tries to load them
- **THEN** the page shows "Could not load the explanations"

### Requirement: Opening an explanation focuses it once

Opening an explanation from the pointer bar SHALL show and highlight its card on the Conversation tab, also when the card arrives after the click. Later visits to the tab SHALL NOT scroll to it or highlight it again.

#### Scenario: Card arrives late

- **GIVEN** the developer clicks Open before the new explanation has loaded
- **WHEN** the explanation arrives
- **THEN** its card scrolls into view and is highlighted

#### Scenario: Later visit

- **GIVEN** an explanation was opened and shown
- **WHEN** the developer leaves the Conversation tab and comes back
- **THEN** the tab does not scroll to the card or highlight it

### Requirement: Conversation tab layout

Each Conversation section SHALL show an icon, its name and its count, and SHALL be shown only when it has something in it. When no section has anything, the tab SHALL say so in one sentence. When the tab is wide enough, Drafts and With the agent SHALL sit side by side, Drafts on the left. Each section SHALL open and close from its heading. Drafts and With the agent SHALL open and close together.

#### Scenario: Only sections with items

- **GIVEN** a review with 1 draft and 1 sent comment, and no explanations or agent replies
- **WHEN** the developer opens the Conversation tab
- **THEN** only the Drafts and With the agent sections are shown

#### Scenario: Nothing yet

- **GIVEN** the Conversation tab is shown and every section is empty
- **WHEN** the developer opens it
- **THEN** the tab shows one sentence saying comments, explanations and replies will show here

#### Scenario: Side by side

- **GIVEN** a monitor wide enough for two columns, with drafts and sent comments
- **WHEN** the developer presses "Send to agent"
- **THEN** the drafts leave the Drafts column on the left and show in the With the agent column on the right

#### Scenario: Close the pair

- **GIVEN** Drafts and With the agent both have items
- **WHEN** the developer clicks the Drafts heading
- **THEN** both sections close, leaving their headings
- **AND** clicking either heading opens both again

#### Scenario: Close one section

- **GIVEN** the Done section is shown
- **WHEN** the developer clicks its heading
- **THEN** only the Done section closes

### Requirement: Hidden lines can be shown from either side

In the side by side layout, each gap of hidden lines SHALL have its buttons to show more lines on both the left and the right side. Either button SHALL show the lines on both sides.

#### Scenario: Reading the right side

- **GIVEN** the side by side layout and a gap of hidden lines above a change
- **WHEN** the developer clicks the button on the right side of the gap
- **THEN** the hidden lines show on both sides

### Requirement: The Preview button shows its state

The Markdown "Preview" button SHALL look like a normal button that can be clicked while it is off, and SHALL be marked as pressed while it is on. It SHALL show a book icon before its name.

#### Scenario: Before the first click

- **GIVEN** a Markdown file is open and the preview is off
- **WHEN** the developer looks at the Preview button
- **THEN** it looks like a normal button, not a greyed out one, with a book icon before its name

#### Scenario: Preview on

- **WHEN** the developer presses "Preview"
- **THEN** the button is marked as pressed

### Requirement: New and deleted files show in one column

A new file and a deleted file SHALL show their lines in one column, in both layouts. Such a file SHALL NOT offer the choice between "Side by side" and "Inline". A file that changed SHALL keep the layout the developer chose.

#### Scenario: New file side by side

- **GIVEN** the developer chose the side by side layout
- **WHEN** the developer opens a file the branch adds
- **THEN** the file's lines show in one column, with no empty half
- **AND** the file header does not offer "Side by side" or "Inline"

#### Scenario: Deleted file side by side

- **GIVEN** the developer chose the side by side layout
- **WHEN** the developer opens a file the branch deletes
- **THEN** the file's lines show in one column, with no empty half

#### Scenario: Changed file

- **GIVEN** the developer chose the side by side layout
- **WHEN** the developer opens a file the branch changes
- **THEN** the diff shows side by side and the layout choice is offered

### Requirement: Conversation items fit the width

On the Conversation tab, a long file path SHALL wrap, and the lines and buttons beside it SHALL stay on one row. Every section SHALL be as wide as the Drafts and With the agent pair.

#### Scenario: Long path

- **GIVEN** an explanation step on a file with a path longer than the card is wide
- **WHEN** the developer opens the Conversation tab
- **THEN** the path wraps and "lines 40-46" shows on one row

#### Scenario: Wide screen

- **GIVEN** a monitor wide enough for Drafts and With the agent side by side
- **WHEN** the developer opens the Conversation tab with an explanation
- **THEN** the Explanations section is as wide as the Drafts and With the agent pair

### Requirement: The selection shows over other highlights

The lines the developer is selecting, and the lines of a comment being written, SHALL show in the selection colour over the highlight of pointed lines and of threads.

#### Scenario: Select pointed lines

- **GIVEN** the developer opened lines 40 to 46 from an explanation, and they show as pointed lines
- **WHEN** the developer selects lines 42 to 44 to comment on them
- **THEN** lines 42 to 44 show in the selection colour, and lines 40, 41, 45 and 46 still show as pointed lines

### Requirement: The centre split is movable

In the side by side diff, the developer SHALL be able to drag the line between the two sides to change how much width each side takes. Each side SHALL keep at least a fifth of the width. A double-click on the line SHALL centre it again. The page SHALL remember the position and use it for every side by side diff. While "Wrap" is on, the sides SHALL keep the remembered position and the line cannot be dragged.

#### Scenario: Drag the line

- **GIVEN** a file shown side by side
- **WHEN** the developer drags the centre line to the left
- **THEN** the base side gets narrower and the branch side gets wider

#### Scenario: Limits

- **WHEN** the developer drags the centre line to the far left of the diff
- **THEN** the base side keeps a fifth of the width

#### Scenario: Remembered

- **GIVEN** the developer moved the centre line
- **WHEN** the developer opens another file side by side, or opens the page again
- **THEN** the centre line is where the developer left it

#### Scenario: Centre again

- **WHEN** the developer double-clicks the centre line
- **THEN** each side takes half the width again

### Requirement: Dismissing done threads

Each item in the Done section of the Conversation tab SHALL offer Dismiss, and the Done section SHALL offer Dismiss all. A resolved thread, or one closed in Azure DevOps, SHALL also offer Dismiss in its header wherever it shows with the code: the diff, the file view, the commits, all changes and the Pull request tab. A dismissed thread SHALL leave the Done list and every view of the code, and SHALL NOT count in the file tree or in moving between threads. A dismissed thread that gets a new comment SHALL show everywhere again. Dismiss and Dismiss all SHALL be text links, like Edit and Delete on a draft, and SHALL NOT show on a closed review.

When the review has dismissed threads, the Conversation tab SHALL offer Show dismissed with their count. While it is on, dismissed threads SHALL show under Done and with the code again, each marked Dismissed and without Dismiss. It SHALL be off when the page opens.

#### Scenario: Dismiss one thread

- **GIVEN** the Done section lists two threads
- **WHEN** the developer presses Dismiss on the first thread
- **THEN** only the second thread is listed under Done
- **AND** the first thread no longer shows in the diff

#### Scenario: Dismiss from the code

- **GIVEN** a resolved thread shows under its lines in the diff
- **WHEN** the developer presses Dismiss in its header
- **THEN** the thread no longer shows in the diff
- **AND** it is not listed under Done

#### Scenario: Dismiss all

- **GIVEN** the Done section lists two threads
- **WHEN** the developer presses Dismiss all
- **THEN** the Done section does not show

#### Scenario: Show dismissed

- **GIVEN** the developer dismissed a done thread
- **WHEN** the developer turns on Show dismissed on the Conversation tab
- **THEN** the thread is listed under Done marked Dismissed
- **AND** it shows in the diff again, marked Dismissed

#### Scenario: New comment

- **GIVEN** the developer dismissed a done thread
- **WHEN** the agent replies in the thread
- **THEN** the thread shows on the Conversation tab and in the diff again

### Requirement: Azure DevOps closed threads are done

On the Conversation tab, an Azure DevOps thread whose status is Fixed, Won't fix, Closed or By design SHALL be listed under Done when the agent replied in it, even when it is not resolved in ExoCode. The developer SHALL be able to dismiss it.

#### Scenario: Closed in Azure DevOps

- **GIVEN** an Azure DevOps thread is Closed in Azure DevOps and the agent replied in it
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed under Done with Dismiss

### Requirement: Folded Azure DevOps threads show their status first

A folded Azure DevOps thread SHALL show "Azure DevOps" and its status at the start of the row, before the author and the preview.

#### Scenario: Folded closed thread

- **GIVEN** an Azure DevOps thread is Closed in Azure DevOps
- **WHEN** the thread is folded
- **THEN** the row starts with "Azure DevOps" and "Closed"

### Requirement: Every thread can be folded

Every thread SHALL have a fold arrow in its header. A folded thread SHALL show as one row with its first author and a preview, and pressing the row SHALL open it again. Resolved threads and threads closed in Azure DevOps SHALL start folded; other threads SHALL start open.

#### Scenario: Fold an open thread

- **GIVEN** an open thread shows in the diff
- **WHEN** the developer presses its fold arrow
- **THEN** the thread shows as one row
- **AND** pressing the row shows the whole thread again

### Requirement: A finished review says so on the branch line

After the developer finishes the review, the second row SHALL say "Finished at" and the short commit the review was
finished at, until the developer reopens the review. The agent status SHALL keep showing what the agent does.

#### Scenario: Finished

- **GIVEN** the review is at commit `a1b2c3d`
- **WHEN** the developer presses Finish review with no drafts
- **THEN** the second row says "Finished at a1b2c3d"
- **AND** the header shows Reopen review in place of Finish review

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

### Requirement: Long lines can wrap

A file shown as lines, as a diff or as a whole file, SHALL have a "Wrap" control at the top right. When it is on, a line wider than the view SHALL continue on the next rows, broken between words where it can, under its one line number. The control SHALL be off until the developer turns it on, and one choice SHALL apply to every file. A preview or a picture SHALL not have the control.

#### Scenario: Wrap a long line

- **GIVEN** `docs/guide.md` with a paragraph on one long line
- **WHEN** the developer presses "Wrap"
- **THEN** the paragraph shows on several rows inside the view, under its one line number

#### Scenario: Comment on a wrapped line

- **GIVEN** "Wrap" is on and line 3 shows on two rows
- **WHEN** the developer clicks line number 3 and saves a comment
- **THEN** the comment is on line 3

#### Scenario: One choice for every file

- **GIVEN** the developer turned on "Wrap" in one file
- **WHEN** the developer opens another file
- **THEN** its long lines wrap too

#### Scenario: Turn it off

- **GIVEN** "Wrap" is on
- **WHEN** the developer presses "Wrap"
- **THEN** each line is on one row again and the view scrolls sideways

#### Scenario: Preview

- **WHEN** the developer previews a Markdown file
- **THEN** there is no "Wrap" control

### Requirement: Comments in the Markdown preview

In the Markdown preview, the developer SHALL be able to comment on a piece of the text: a heading, a paragraph, a list item, a table row or a code block. Each piece SHALL show a comment control when the developer points at it or moves to it with the keyboard. The comment SHALL be on the branch lines that the piece comes from, as if the developer selected those lines in the lines view. A review that is read only SHALL show no comment control.

#### Scenario: Comment on a paragraph

- **GIVEN** the developer previews `docs/guide.md`, where a paragraph is line 3
- **WHEN** the developer points at the paragraph, presses its comment control and saves a comment
- **THEN** the comment shows under the paragraph
- **AND** in the lines view the comment is on line 3

#### Scenario: A piece of several lines

- **GIVEN** a paragraph written on lines 12 to 16
- **WHEN** the developer presses its comment control
- **THEN** the new comment names lines 12 to 16

#### Scenario: List items inside a list item

- **GIVEN** a list item on line 5 with two items inside it on lines 6 and 7
- **WHEN** the developer points at the item on line 6
- **THEN** only that item shows its comment control, and a comment made there is on line 6

### Requirement: Threads show in the Markdown preview

The Markdown preview SHALL show the threads, new comments and explanation notes of the file's branch lines under the piece of text those lines belong to. Lines that belong to no piece, such as a blank line, SHALL count with the piece before them. Threads on base lines, which the preview does not show, SHALL be listed above the preview.

#### Scenario: A thread made in the lines view

- **GIVEN** a thread on line 3 of `docs/guide.md`, where a paragraph is line 3
- **WHEN** the developer presses "Preview"
- **THEN** the thread shows under that paragraph

#### Scenario: A thread on a deleted line

- **GIVEN** a thread on a base line of a changed `README.md`
- **WHEN** the developer presses "Preview"
- **THEN** the thread is listed above the rendered text

### Requirement: Open the review's folder

The review page SHALL offer to show the review's folder in the file manager of the computer ExoCode runs on. The control SHALL say which folder it opens. The page SHALL only be able to ask for the folder of an open review, never for a folder it names itself, and SHALL say why when the folder cannot be shown. The control SHALL stay usable when the review is closed, as it changes nothing.

#### Scenario: Open the folder

- **GIVEN** a review of a branch in the folder `C:/dev/app` is open
- **WHEN** the engineer chooses "Open folder"
- **THEN** the file manager shows `C:/dev/app`

#### Scenario: The request names another folder

- **WHEN** a request to open a review's folder names another folder
- **THEN** only the review's own folder is shown

#### Scenario: The folder cannot be shown

- **GIVEN** the review's folder was deleted
- **WHEN** the engineer chooses "Open folder"
- **THEN** the page says the folder is not there

#### Scenario: The review is closed

- **GIVEN** the review was finished and closed, and ExoCode still runs
- **WHEN** the engineer chooses "Open folder"
- **THEN** the file manager shows the review's folder
