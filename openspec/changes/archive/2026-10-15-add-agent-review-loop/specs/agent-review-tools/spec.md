# Spec Delta

## Purpose

Gives an AI agent such as Claude Code a set of tools to run the review loop: open a review for the developer, wait for the developer's comments or approval, answer each comment, refresh after committing, and close the review.

## ADDED Requirements

### Requirement: Agent connection on standard input and output

The tool SHALL serve the agent tools over the Model Context Protocol on standard input and output when it is started with no arguments. In that mode it SHALL write nothing to standard output except protocol messages, and SHALL start the review web server only when the first review is opened.

#### Scenario: Agent starts the tool

- **WHEN** an MCP client starts `branchview` with no arguments
- **THEN** the client can list the tools `open_review`, `wait_for_feedback`, `reply_to_comment`, `refresh_review`, `get_review_status` and `close_review`

#### Scenario: Nothing else on standard output

- **GIVEN** the tool runs as an agent connection
- **WHEN** reviews are opened, git runs, the browser starts and the web server logs requests
- **THEN** standard output carries only protocol messages and every log line goes to standard error

#### Scenario: Web server starts on first use

- **GIVEN** the tool runs as an agent connection and no review has been opened
- **WHEN** the client lists the tools
- **THEN** no web server is listening

#### Scenario: Client disconnects

- **WHEN** the MCP client closes the connection
- **THEN** the tool stops, and so does the web server

### Requirement: Open a review

The `open_review` tool SHALL open a review of a branch in a repo, open it in the developer's browser, and return the review id, the review address, the branch, the base, the number of changed files and the pull request link when one is known. The branch SHALL default to the checked-out branch and the base to the default branch.

#### Scenario: Current branch

- **GIVEN** a repo with `feature/x` checked out and 12 changed files against `main`
- **WHEN** the agent calls `open_review` with only the repo path
- **THEN** the browser opens the review of `feature/x`
- **AND** the result holds the review id, the address, `feature/x`, `main` and 12 changed files

#### Scenario: Same review again

- **GIVEN** the agent already opened a review of `feature/x` and the page is open in the browser
- **WHEN** the agent calls `open_review` for `feature/x` again
- **THEN** the same review id is returned, existing comments are kept and no second browser tab opens

#### Scenario: Not a repo or unknown branch

- **WHEN** the agent calls `open_review` with a folder that is not a git repo, or a branch that does not exist
- **THEN** the call fails with a message that says which

#### Scenario: Reopening a closed review

- **GIVEN** a review the agent closed
- **WHEN** the agent calls `open_review` for the same branch
- **THEN** the review is open again with its comments

### Requirement: Wait for feedback

The `wait_for_feedback` tool SHALL wait until the developer sends a batch or approves, then return either the batch or the approval. When nothing arrives within the timeout (600 seconds unless the agent sets it) it SHALL return a pending result. While it waits it SHALL send progress notifications so the call stays open.

#### Scenario: Developer sends a batch

- **GIVEN** the agent is waiting for feedback on a review
- **WHEN** the developer sends three comments
- **THEN** the call returns status `feedback` with the three comments

#### Scenario: Developer approves

- **GIVEN** the agent is waiting for feedback on a review
- **WHEN** the developer approves the review
- **THEN** the call returns status `approved`

#### Scenario: Timeout

- **GIVEN** the agent waits with a timeout of 60 seconds
- **WHEN** the developer neither sends nor approves within 60 seconds
- **THEN** the call returns status `pending`

#### Scenario: Batch already waiting

- **GIVEN** the developer sent a batch while the agent was not waiting
- **WHEN** the agent calls `wait_for_feedback`
- **THEN** the call returns that batch at once

#### Scenario: Several batches waiting

- **GIVEN** the developer sent two batches while the agent was not waiting
- **WHEN** the agent calls `wait_for_feedback` twice
- **THEN** the first call returns the older batch and the second call returns the newer one

#### Scenario: Progress while waiting

- **GIVEN** the agent's call asked for progress
- **WHEN** the call has waited 15 seconds
- **THEN** the agent has received at least one progress notification

#### Scenario: Agent cancels

- **GIVEN** the agent is waiting for feedback
- **WHEN** the agent cancels the call
- **THEN** the wait stops and no batch is marked as handed over

### Requirement: Feedback carries its context

Each comment in a feedback batch SHALL carry the thread id, the file, the side, the first and last line, the commit the lines refer to, the text of those lines, the comment text, whether the thread is outdated, and, when the comment replies in an existing thread, the comment it answers with its source and author.

#### Scenario: New comment on a range

- **GIVEN** the developer commented "Use a guard clause" on lines 40 to 42 of the branch side of `src/a.cs` at commit `47be001`
- **WHEN** the agent receives the batch
- **THEN** the comment holds its thread id, `src/a.cs`, side `head`, lines 40 to 42, commit `47be001`, the text of lines 40 to 42 and "Use a guard clause"
- **AND** it does not answer an earlier comment

#### Scenario: Reply to the agent

- **GIVEN** a thread where the agent replied "Done, extracted a method"
- **WHEN** the developer replies "Name it after what it checks" and sends it
- **THEN** the agent receives the reply with the thread's current file, side, lines and code
- **AND** the reply says it answers "Done, extracted a method" written by the agent in BranchView

#### Scenario: Outdated thread

- **GIVEN** an outdated thread
- **WHEN** the developer replies in it and sends the reply
- **THEN** the reply is marked outdated and carries the lines and code the thread was written on

### Requirement: Reply to a comment

The `reply_to_comment` tool SHALL add the agent's reply to a thread and show it on the page at once. It SHALL resolve the thread when the agent asks to resolve it, reopen it when the agent asks to reopen it, and leave the resolved state alone otherwise.

#### Scenario: Reply and resolve

- **WHEN** the agent replies "Fixed in 9c1e2f0" to a thread and asks for it to be resolved
- **THEN** the reply appears in the thread with the Agent badge and the thread is resolved

#### Scenario: Reply without resolving

- **WHEN** the agent replies "Why should this be async?" to a thread without asking to resolve it
- **THEN** the reply appears and the thread stays open

#### Scenario: Unknown thread

- **WHEN** the agent replies to a thread id that does not exist in the review
- **THEN** the call fails with a message that the thread does not exist

#### Scenario: Empty reply

- **WHEN** the agent replies with no text
- **THEN** the call fails and nothing is added

### Requirement: Refresh after committing

The `refresh_review` tool SHALL check the branch for new commits at once, update the review and the page, and return the new branch commit, the files whose changes differ from what the agent last saw through `open_review` or `refresh_review`, and the threads that became outdated.

#### Scenario: Agent committed fixes

- **GIVEN** the agent last refreshed at commit `47be001` and then committed changes to `src/a.cs` and `src/b.cs`
- **WHEN** the agent calls `refresh_review`
- **THEN** the result holds the new commit and lists `src/a.cs` and `src/b.cs`
- **AND** the page shows the new commit without waiting for its own check

#### Scenario: Nothing new

- **GIVEN** no commit since the agent's last refresh
- **WHEN** the agent calls `refresh_review`
- **THEN** the result holds the same commit and no changed files

#### Scenario: A commit outdates a thread

- **GIVEN** a thread on lines that the agent's new commit changed
- **WHEN** the agent calls `refresh_review`
- **THEN** the result lists that thread as outdated

### Requirement: Review status

The `get_review_status` tool SHALL return how many changed files are ticked as viewed out of the total, how many drafts the developer has not sent, how many batches were sent and how many of them the agent has not received yet, how many threads are open, resolved and outdated, and whether the review is approved or closed.

#### Scenario: Developer is mid-review

- **GIVEN** a review with 5 of 12 files viewed, 2 drafts and 1 batch already handed to the agent
- **WHEN** the agent calls `get_review_status`
- **THEN** the result shows 5 of 12 viewed, 2 open drafts, 1 sent batch and 0 batches not yet received

### Requirement: Close a review

The `close_review` tool SHALL close a review: the page SHALL show that the review is closed and SHALL stop accepting new comments, and the other tools SHALL fail for that review until it is opened again.

#### Scenario: Closing

- **GIVEN** the page of a review is open
- **WHEN** the agent calls `close_review`
- **THEN** the page shows "Review closed" without a reload and comment controls are disabled

#### Scenario: Tools after closing

- **GIVEN** a closed review
- **WHEN** the agent calls `wait_for_feedback` for it
- **THEN** the call fails with a message that the review is closed

### Requirement: Unknown review

Every tool that takes a review id SHALL fail with a clear message when the id does not belong to a review opened by this tool process.

#### Scenario: Id from another session

- **GIVEN** the tool was restarted
- **WHEN** the agent calls `wait_for_feedback` with a review id from before the restart
- **THEN** the call fails with a message to call `open_review` first
