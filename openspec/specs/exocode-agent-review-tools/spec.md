# exocode-agent-review-tools Specification

## Purpose
Gives the agent (for example Claude Code) the tools it needs to run a review with the developer: open the review in the developer's browser, wait for the developer's comments or finish, answer each comment, refresh after committing, show and explain code, and close the review.

## Requirements

### Requirement: Agent connection

When the agent's client starts `exocode` with no arguments, the tool SHALL offer the agent its review tools. Nothing the tool does SHALL break that connection by writing its own output into it, and the review page SHALL become reachable only when the first review is opened.

#### Scenario: Agent starts the tool

- **WHEN** the agent's client starts `exocode` with no arguments
- **THEN** the client can list the tools `open_review`, `wait_for_feedback`, `reply_to_comment`, `refresh_review`, `get_review_status` and `close_review`

#### Scenario: Log output does not break the connection

- **GIVEN** the tool runs as an agent connection
- **WHEN** reviews are opened, git runs, the browser starts and the review server logs requests
- **THEN** the agent keeps receiving well-formed tool results, and none of that log output reaches the agent as part of the connection

#### Scenario: Review server starts on first use

- **GIVEN** the tool runs as an agent connection and no review has been opened
- **WHEN** the client lists the tools
- **THEN** no review server is running yet

#### Scenario: Client disconnects

- **WHEN** the agent's client closes the connection
- **THEN** the tool stops, and so does the review server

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

### Requirement: Wait for feedback

The `wait_for_feedback` tool SHALL wait until the developer sends a batch or finishes the review, then return either the batch or the finish. A batch the developer sent with Finish review SHALL be marked `finished: true`, so the agent closes the review after handling it. When nothing arrives within the timeout (600 seconds unless the agent sets it) it SHALL return a pending result. While it waits it SHALL send the agent progress so the call stays open.

#### Scenario: Developer sends a batch

- **GIVEN** the agent is waiting for feedback on a review
- **WHEN** the developer sends three comments
- **THEN** the call returns status `feedback` with the three comments

#### Scenario: Developer finishes without drafts

- **GIVEN** the agent is waiting for feedback on a review
- **WHEN** the developer finishes the review with no drafts
- **THEN** the call returns status `finished`

#### Scenario: Developer finishes with drafts

- **GIVEN** the developer has one draft
- **WHEN** they finish the review
- **THEN** the next wait returns that comment as feedback with `finished: true`
- **AND** no further wait returns anything for it

#### Scenario: Timeout

- **GIVEN** the agent waits with a timeout of 60 seconds
- **WHEN** the developer neither sends nor finishes within 60 seconds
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
- **THEN** the agent has received progress at least once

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
- **AND** the reply says it answers "Done, extracted a method" written by the agent in ExoCode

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

The `get_review_status` tool SHALL return how many changed files are ticked as viewed out of the total, how many drafts the developer has not sent, how many batches were sent and how many of them the agent has not received yet, how many threads are open, resolved and outdated, and whether the developer finished the review and whether it is closed.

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

Every tool that takes a review id SHALL fail with a clear message when the id does not belong to a review opened since the tool last started.

#### Scenario: Id from another session

- **GIVEN** the tool was restarted
- **WHEN** the agent calls `wait_for_feedback` with a review id from before the restart
- **THEN** the call fails with a message to call `open_review` first

### Requirement: Opening a review for a live session

The `open_review` tool SHALL accept a `mode` (`workingTree` or `committed`), and SHALL return in `watchCommand` the command the agent runs in the background to be told about new feedback. The agent instructions SHALL tell the agent to leave the mode out in both loops, and never to make a branch to use as the base.

#### Scenario: Open in working tree mode

- **GIVEN** the agent is chatting with the developer on the checked-out branch
- **WHEN** the agent opens a review without a mode
- **THEN** the review opens in working tree mode
- **AND** the result names the mode and gives the background watch command for this review in `watchCommand`

#### Scenario: Agent instructions describe both loops

- **WHEN** an agent connects to ExoCode
- **THEN** the instructions ExoCode gives the agent describe the pre-merge loop and the live companion loop, and say that in the live loop the agent commits only when the developer asks
- **AND** they tell the agent to leave the mode out in both loops

### Requirement: Guidance on pointing

The agent instructions SHALL tell the agent to explain code with an explanation whenever it describes or walks through code in a repo with a review open, and to say only one short line about it in the chat; to point at a single place with a pointer; and to name lines as plain text when a review page is open and as links when none is.

#### Scenario: Instructions mention pointers

- **WHEN** an agent connects to ExoCode
- **THEN** the instructions ExoCode gives the agent say when to explain, when to point, how to name lines in the chat, and to keep the chat to one line per explanation

### Requirement: Branch open in another session

The system SHALL refuse to open a review of a branch whose review another running ExoCode session has open, unless the agent asks to take it over. The refusal SHALL say when the other session started and tell the agent to ask the developer before taking over.

#### Scenario: Second session opens the same branch

- **GIVEN** a Claude Code session has a review of `feature/x` open
- **WHEN** an agent in a second session opens a review of `feature/x`
- **THEN** the open fails and says the branch is open in another session, and that the agent can take it over if the developer agrees

#### Scenario: Taking over

- **GIVEN** a Claude Code session has a review of `feature/x` open with three threads
- **WHEN** an agent in a second session opens a review of `feature/x` and asks to take it over
- **THEN** the review opens in the second session with the three threads

#### Scenario: Other session ended

- **GIVEN** the session that had a review of `feature/x` open has ended or crashed
- **WHEN** an agent in another session opens a review of `feature/x`
- **THEN** the review opens without asking to take over

#### Scenario: Agent of a taken-over review

- **GIVEN** the review the agent works on was taken over by another session
- **WHEN** the agent waits for feedback or replies to a comment
- **THEN** the call fails and says the review moved to another session and must not be reopened unless the developer asks

### Requirement: Showing code by default

The agent instructions SHALL tell the agent to show code it shows, explains or discusses in a git repo through ExoCode, whether or not the developer mentioned ExoCode. They SHALL tell it to open a review first when none is open, to name lines as plain text when a review page is open and as links whose text names the file and lines when none is, to paste code only when asked or for a line or two, and to name the file and lines without a link when ExoCode cannot show the code.

#### Scenario: Developer asks about code without naming ExoCode

- **GIVEN** no review is open in the conversation
- **WHEN** the developer asks the agent to explain a function in the repo
- **THEN** the instructions tell the agent to open a review of the current branch, say in one line that the page opened to show code, and explain the function in ExoCode

#### Scenario: Page open

- **GIVEN** the review page is open in the browser
- **WHEN** the agent names `src/a.cs` lines 40 to 52 in the chat
- **THEN** the instructions tell it to write `src/a.cs:40-52` as plain text, so no new browser tab opens

#### Scenario: Branch held by another session

- **GIVEN** another ExoCode session has the branch open
- **WHEN** the agent wants to show code
- **THEN** the instructions tell the agent to name the file and lines without a link, and not to take the review over unless the developer asks

#### Scenario: Instructions mention the default

- **WHEN** an agent connects to ExoCode
- **THEN** the instructions ExoCode gives the agent say that ExoCode is the default way to show code, even when the developer did not mention ExoCode

### Requirement: Pointing at lines

The `point_at` tool SHALL let the agent point at lines of a review and get back their link and, in `pageOpen`, whether a review page is open. `open_review` SHALL give the agent, in `pointerLinkPattern`, what it needs to build links without a tool call, and SHALL also say in `pageOpen` whether a review page is open.

#### Scenario: Link and page state

- **WHEN** the agent points at `src/a.cs` lines 40 to 52
- **THEN** it gets back the link to those lines and whether a review page is open

#### Scenario: Link base for plain links

- **WHEN** the agent opens a review
- **THEN** the result includes the address pattern for plain pointer links and whether a review page is open

#### Scenario: File not in the repo

- **WHEN** the agent points at a file that is not in the branch
- **THEN** the request is refused with a message naming the file

### Requirement: Explaining code

The `explain` tool SHALL let the agent explain code in a review with a title, a summary and a list of steps, each with a file, a side, the lines and a note. The result SHALL hold the explanation's id, whether a review page is open (`pageOpen`), and a link for each step.

#### Scenario: Explanation made

- **WHEN** the agent explains code with 2 steps
- **THEN** it gets back the explanation's id, whether a review page is open, and 2 links

#### Scenario: Closed review

- **GIVEN** the review is closed
- **WHEN** the agent explains code in it
- **THEN** the request is refused with a message that the review is closed

### Requirement: A failed open gives the branch back

When opening a review fails after this session claimed the branch from another session, the system SHALL release the claim, so no session is left holding a branch whose review is not open.

#### Scenario: Open fails after the claim

- **GIVEN** the developer agreed to take over a branch that another session has open
- **WHEN** the review's saved state cannot be loaded
- **THEN** the open fails and this session does not hold the branch

### Requirement: The finish says whether to request a human review or open a pull request

The `finished` result of `wait_for_feedback`, and a feedback result with `finished: true`, SHALL carry `requestHumanReview: true` when the developer asked for a human review, and `createPullRequest: true` when they asked for a pull request to be opened, and SHALL leave each field out otherwise. `get_review_status` SHALL report both while the review is finished.

#### Scenario: Finish with a human review request

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer finishes with "Request human review" ticked
- **THEN** the call returns status `finished` with `requestHumanReview: true`

#### Scenario: Finish with a pull request request

- **GIVEN** the agent is waiting for feedback on a branch without a pull request
- **WHEN** the developer finishes with "Create pull request" ticked
- **THEN** the call returns status `finished` with `createPullRequest: true` and no `requestHumanReview` field

#### Scenario: Finish without one

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer finishes with the checkbox not ticked
- **THEN** the result has no `requestHumanReview` or `createPullRequest` field

#### Scenario: Review saved before the choice existed

- **GIVEN** a review finished and saved by an earlier ExoCode
- **WHEN** it is opened again
- **THEN** it is finished with no human review or pull request request

### Requirement: The finish carries the review outcome

The `finished` result of `wait_for_feedback`, and a feedback result with `finished: true`, SHALL carry `reviewOutcome` when the developer chose one: `approve`, `approveWithComments` or `commentsForAuthor`. It SHALL leave the field out otherwise. `get_review_status` SHALL report it while the review is finished. A finish that asks for a review outcome together with a human review or a new pull request SHALL be refused.

#### Scenario: Finish with an outcome

- **GIVEN** the agent is waiting for feedback on a colleague's pull request
- **WHEN** the developer finishes with "I have comments for the author"
- **THEN** the call returns status `finished` with `reviewOutcome: "commentsForAuthor"`

#### Scenario: Finish without an outcome

- **GIVEN** the agent is waiting for feedback on a colleague's pull request
- **WHEN** the developer finishes with no outcome chosen
- **THEN** the result has no `reviewOutcome` field

#### Scenario: Outcome and a request together

- **GIVEN** an open review
- **WHEN** a finish asks for both a review outcome and a human review
- **THEN** the finish is refused and the review is not finished

### Requirement: The finish says the next steps

When the finish carries `requestHumanReview`, `createPullRequest` or `reviewOutcome`, the result SHALL also carry `nextSteps`: the steps the agent takes after `close_review`, in plain words. The steps SHALL name the team's skill to use first, and SHALL ask the agent to report one line per step. A finish with none of them SHALL have no `nextSteps`.

#### Scenario: Steps for an approval

- **GIVEN** the agent is waiting for feedback on a colleague's pull request
- **WHEN** the developer finishes with "I approve"
- **THEN** `nextSteps` says to post the agreed comments, vote Approved, then complete the review with a skill that tracks pull request reviews, when one is installed, and report each step

#### Scenario: Steps for a human review request

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer finishes with "Request human review" ticked
- **THEN** `nextSteps` says to request the review with a skill that tracks pull request reviews, when one is installed

#### Scenario: No steps

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer finishes with nothing chosen
- **THEN** the result has no `nextSteps` field

### Requirement: The next steps name the vote

For a review outcome, `nextSteps` SHALL name the vote: "Approved" for `approve`, "Approved with suggestions" for `approveWithComments`, and no vote for `commentsForAuthor`.

#### Scenario: Comments for the author

- **GIVEN** the agent is waiting for feedback on a colleague's pull request
- **WHEN** the developer finishes with "I have comments for the author"
- **THEN** `nextSteps` says to post the agreed comments and not to vote

### Requirement: A leftover session file of another program

The system SHALL treat the session that had a branch open as ended when the process its file names is now another program, including a program the system does not let ExoCode ask about.

#### Scenario: The process number went to a protected program

- **GIVEN** the session that had a review of `feature/x` open ended without closing it
- **AND** the computer gave its process number to a system program the engineer's account may not ask about
- **WHEN** an agent opens a review of `feature/x`
- **THEN** the review opens without asking to take over

### Requirement: A failed call says why

A tool call that fails SHALL tell the agent the reason, also when ExoCode did not expect the failure.

#### Scenario: Unexpected failure

- **WHEN** a tool call fails for a reason ExoCode did not expect
- **THEN** the error the agent gets says what went wrong
