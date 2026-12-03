## MODIFIED Requirements

### Requirement: Comment counts in the tree

The page SHALL show, next to each file in the tree, separate counts for the agent's explanation steps and replies, the developer's own open threads, and open pull request comments, each with its own icon, and SHALL mark files that hold drafts.

#### Scenario: File with threads

- **GIVEN** `src/a.cs` has 3 of the developer's threads, 1 of them resolved, and one draft
- **WHEN** the tree is shown
- **THEN** `src/a.cs` shows 2 open threads of the developer's and a draft marker

#### Scenario: Three kinds on one file

- **GIVEN** a file has an explanation step, one open thread of the developer's and one open pull request comment
- **THEN** its row shows the agent mark, the developer mark and the pull request speech bubble, each with a count of 1

### Requirement: Opening the page from a pointer

The page SHALL handle a pointer link whether the review page is already open or not, and SHALL bring the existing tab to the pointed lines when the browser reuses it.

#### Scenario: Page already open in another tab

- **GIVEN** the review page is open in one tab
- **WHEN** the developer opens a pointer link, which opens a second tab
- **THEN** the second tab shows the pointed lines with all review features working

#### Scenario: Browser has not opened the review yet

- **GIVEN** the browser has never opened this review in this session
- **WHEN** the developer opens a pointer link
- **THEN** the page says to open the review from the agent's review link first, and shows no review data

#### Scenario: Highlight clears

- **GIVEN** the page shows a highlighted range from a pointer link
- **WHEN** the developer clicks elsewhere in the diff or opens another file
- **THEN** the highlight closes and the address no longer carries the pointer

### Requirement: Tabs

The page SHALL show tabs under the header in this order: Changed Files, Whole Repo, Conversation when the review has drafts, sent comments, agent replies or explanations, and Pull Request when the branch has a pull request or kept comments from one. Each count on a tab SHALL say on hover what it counts. The open file SHALL stay the same when the developer moves between tabs.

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

### Requirement: Only files with comments

The file list on Changed Files and Whole Repo SHALL have a "Comments" checkbox, marked with the comment icon, that shows only the files with active comments: open threads of the developer or the agent, explanation steps, open pull request comments, drafts and unsaved comments. Resolved and closed comments SHALL NOT count. It SHALL work together with the name filter.

#### Scenario: Narrow to commented files

- **GIVEN** five changed files: one with an open thread, one with an open pull request comment, one with an explanation step, one with only a resolved thread and one with only a closed pull request comment
- **WHEN** the developer ticks "Comments"
- **THEN** the file list shows the first three files and not the last two

### Requirement: Conversation tab

The Conversation tab SHALL list, in this order: Explanations, newest first; Drafts, the comments not yet sent, with a "Send to agent (N)" button; With the agent, open threads where the developer's sent comment is last; Waiting for you, open threads where the agent's reply is last; and Done, resolved threads with an agent reply. Each thread item SHALL show its file, its lines and its last comment, and SHALL open its lines when picked.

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

### Requirement: Markdown as Azure DevOps shows it

Comments, explanations, the pull request description and the Markdown preview SHALL render Markdown with GitHub's rules, as Azure DevOps does in pull requests: tables, task lists, strikethrough and bare links. Raw HTML SHALL NOT be rendered.

#### Scenario: Table in a comment

- **WHEN** a comment holds a Markdown table
- **THEN** the page shows it as a table

#### Scenario: Raw HTML

- **WHEN** a comment holds `<script>` or other HTML
- **THEN** the HTML is not rendered

## ADDED Requirements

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
