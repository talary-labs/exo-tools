# exocode-review-comments Specification

## Purpose
Lets the developer comment on the code in a review, keep comments as drafts, send them to the agent in batches, talk them through with the agent in threads, and finish the review. Every comment stays attached to the code it was written on.

## Requirements

### Requirement: Comment on a line or a range of lines

The system SHALL let the developer start a comment on one line or on a contiguous range of lines, on either side of a diff, and on any line of an unchanged file shown in whole-repo mode.

#### Scenario: One line

- **GIVEN** the developer has the diff of `src/a.cs` open
- **WHEN** the developer clicks the line number of line 42 on the branch side
- **THEN** a comment editor opens under line 42 on the branch side

#### Scenario: Range of lines

- **GIVEN** the developer has the diff of `src/a.cs` open
- **WHEN** the developer drags across the line numbers of lines 40 to 45 on the branch side
- **THEN** lines 40 to 45 are highlighted and a comment editor opens under line 45

#### Scenario: Base side

- **WHEN** the developer clicks the line number of line 10 on the base side of a diff
- **THEN** the comment is attached to line 10 of the merge base version of the file

#### Scenario: Unchanged file

- **GIVEN** the tree shows the whole repo and the developer has opened an unchanged file
- **WHEN** the developer clicks the line number of line 7
- **THEN** a comment editor opens under line 7

#### Scenario: Cancel

- **GIVEN** a comment editor is open with text in it
- **WHEN** the developer cancels
- **THEN** the editor closes and no comment is kept

#### Scenario: Empty comment

- **WHEN** the developer tries to save a comment with no text
- **THEN** the comment is not saved

### Requirement: New comments are drafts

The system SHALL keep every new comment and every new reply written by the developer as a draft until the developer sends it. Drafts SHALL be editable and deletable, and SHALL NOT be seen by the agent.

#### Scenario: Saving a comment

- **WHEN** the developer saves a comment on line 42
- **THEN** the comment appears at line 42 marked as a draft, in the draft colour

#### Scenario: Editing a draft

- **GIVEN** a draft comment
- **WHEN** the developer edits its text and saves
- **THEN** the draft shows the new text

#### Scenario: Deleting a draft

- **GIVEN** a thread whose only comment is a draft
- **WHEN** the developer deletes the draft
- **THEN** the comment and its thread are removed

#### Scenario: Drafts survive a reload

- **GIVEN** the developer saved two drafts
- **WHEN** the developer reloads the page or reopens the review later
- **THEN** both drafts are still there

#### Scenario: Agent does not see drafts

- **GIVEN** the developer has saved drafts and has not sent them
- **WHEN** the agent waits for feedback
- **THEN** the agent receives none of the drafts

### Requirement: Send all drafts as one batch

The system SHALL send every draft in the review to the agent as one batch when the developer presses the send button, and SHALL then show those comments as sent. A sent comment SHALL NOT be editable or deletable.

#### Scenario: Sending drafts

- **GIVEN** three drafts in two files
- **WHEN** the developer presses "Send to agent (3)"
- **THEN** the agent receives one batch with the three comments
- **AND** the three comments are shown as sent and can no longer be edited or deleted

#### Scenario: Nothing to send

- **GIVEN** a review with no drafts
- **WHEN** the page is shown
- **THEN** the send button shows "Send to agent (0)" and cannot be pressed

#### Scenario: Batches sent while the agent is busy

- **GIVEN** the agent is not waiting for feedback
- **WHEN** the developer sends a batch
- **THEN** the batch is kept and handed to the agent the next time it waits for feedback

#### Scenario: Each batch is handed over once

- **GIVEN** the agent has received a batch
- **WHEN** the agent waits for feedback again
- **THEN** the agent does not receive that batch again

### Requirement: Threads and replies

The system SHALL group a comment and its replies into a thread. The developer SHALL be able to reply in any thread; the agent SHALL be able to reply in any thread. Each comment SHALL show who wrote it: You for the developer, Agent for the agent.

#### Scenario: Developer replies

- **GIVEN** a thread with a sent comment and a reply from the agent
- **WHEN** the developer writes a reply in the thread
- **THEN** the reply is added to the thread as a draft and is sent with the next batch

#### Scenario: Agent replies

- **GIVEN** a thread with a sent comment
- **WHEN** the agent replies to the thread
- **THEN** the reply appears in the thread with the Agent badge, without a page reload

#### Scenario: Who wrote what

- **WHEN** a thread holds comments from the developer and the agent
- **THEN** each developer comment shows the You badge and each agent comment shows the Agent badge

### Requirement: Resolve and reopen threads

The system SHALL let the developer and the agent mark a thread as resolved and reopen it. A resolved thread SHALL fold down to one line that can be expanded, and an expanded folded thread SHALL fold again from a down arrow at its top.

#### Scenario: Developer resolves

- **WHEN** the developer resolves a thread
- **THEN** the thread folds down to one line showing its first words and that it is resolved

#### Scenario: Fold again

- **GIVEN** the developer expanded a resolved thread
- **WHEN** they click the down arrow at its top
- **THEN** the thread folds down to one line again

#### Scenario: Agent resolves

- **WHEN** the agent replies to a thread and asks for it to be resolved
- **THEN** the reply is added and the thread is shown as resolved

#### Scenario: Reopening

- **GIVEN** a resolved thread
- **WHEN** the developer reopens it
- **THEN** the thread is shown in full again

#### Scenario: Thread with only drafts

- **GIVEN** a thread whose only comment is a draft
- **WHEN** the page is shown
- **THEN** the thread cannot be resolved, and it shows no Reply or Resolve button, only the draft's Edit and Delete

### Requirement: Comments stay attached to their code

The system SHALL record, for every thread, the commit, side, lines and code it was written on. When new commits change the branch, a thread whose lines did not change SHALL move with those lines, and a thread whose lines changed or whose file was deleted SHALL be marked outdated.

#### Scenario: Lines above are added

- **GIVEN** a thread on lines 40 to 45 of `src/a.cs`
- **WHEN** a new commit inserts 3 lines at line 10 and does not touch lines 40 to 45
- **THEN** the thread is shown on lines 43 to 48

#### Scenario: Commented lines change

- **GIVEN** a thread on lines 40 to 45 of `src/a.cs`
- **WHEN** a new commit changes line 43
- **THEN** the thread is marked outdated
- **AND** it still shows the code it was written on

#### Scenario: File renamed

- **GIVEN** a thread on line 12 of `src/a.cs`
- **WHEN** a new commit renames `src/a.cs` to `src/b.cs` without changing line 12
- **THEN** the thread is shown on line 12 of `src/b.cs`

#### Scenario: File deleted

- **GIVEN** a thread on `src/a.cs`
- **WHEN** a new commit deletes `src/a.cs`
- **THEN** the thread is marked outdated

#### Scenario: Outdated stays outdated

- **GIVEN** an outdated thread
- **WHEN** a later commit restores the original lines
- **THEN** the thread stays outdated

### Requirement: Comments are kept with the review

The system SHALL keep threads, comments, their draft or sent state, resolved state, outdated state, the batches sent and the finish with the review, so they come back when the same review is opened again, and SHALL keep earlier viewed ticks when it upgrades a review saved by an earlier version.

#### Scenario: Reopening a review

- **GIVEN** a review with sent comments, an agent reply and a resolved thread
- **WHEN** the tool is restarted and the same review is opened
- **THEN** the comments, the reply and the resolved state are all shown as before

#### Scenario: Review saved by the earlier version

- **GIVEN** a review saved before comments existed, with 4 files ticked as viewed
- **WHEN** the review is opened
- **THEN** the 4 files are still ticked and the review has no comments

#### Scenario: Review approved by an earlier version

- **GIVEN** a review saved when the page had Approve, and approved
- **WHEN** the review is opened
- **THEN** it opens as finished

### Requirement: Comments on uncommitted code

The developer SHALL be able to comment on uncommitted code in a working tree review. Such a comment SHALL follow its lines while the files keep changing, and SHALL be marked outdated when its lines change, in the same way as comments on commits.

#### Scenario: Comment survives an unrelated edit

- **GIVEN** a comment on line 40 of uncommitted `src/a.cs`
- **WHEN** 3 lines are inserted at the top of `src/a.cs` and the file is saved
- **THEN** the comment is shown on line 43 and is not outdated

#### Scenario: Commented lines change

- **GIVEN** a comment on line 40 of uncommitted `src/a.cs`
- **WHEN** line 40 is changed and saved
- **THEN** the comment is marked outdated and still shows the code it was written on

#### Scenario: Uncommitted code is committed unchanged

- **GIVEN** a comment on line 40 of uncommitted `src/a.cs`
- **WHEN** the file is committed without further edits
- **THEN** the comment stays on line 40 and is not outdated

#### Scenario: Agent sees where the comment was written

- **GIVEN** a comment written on uncommitted code
- **WHEN** the comment is sent to the agent
- **THEN** the feedback says the comment was written on the working tree, and carries the file, lines and code as for any comment

### Requirement: Reviews saved by PreMerge are kept

The system SHALL open a review saved by PreMerge, the tool's earlier name, with its threads, comments, viewed ticks and finish.

#### Scenario: First open after the rename

- **GIVEN** a branch has a review saved by PreMerge with two threads
- **WHEN** the agent opens a review of that branch with ExoCode
- **THEN** the two threads are shown as the developer's threads, with their comments

### Requirement: Finish ends the review loop

The system SHALL let the developer finish the review, and SHALL send every draft with the finish so the agent handles those comments first. Pressing "Finish review" SHALL open a dialog that says what will happen, how many drafts are sent with the finish, and offers a "Request human review" checkbox, or a "Create pull request" checkbox when the branch has no pull request, with Finish and Cancel. Each checkbox SHALL remember its own last choice. A waiting agent SHALL be told that the review is finished, and whether the developer asked for a human review, a new pull request or a review outcome. Sending a new batch after a finish SHALL undo the finish. The developer SHALL be able to reopen a finished review, which undoes the finish and its requests and withdraws a finish the agent has not received yet.

#### Scenario: Finishing

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer presses "Finish review" with no drafts, then Finish in the dialog
- **THEN** the agent is told that the review is finished
- **AND** the page shows that the review was finished at the current branch commit

#### Scenario: Finishing with drafts

- **GIVEN** two drafts that were not sent
- **WHEN** the developer presses "Finish review"
- **THEN** the dialog says "2 drafts will be sent with it."
- **AND** after Finish, both drafts are sent to the agent with the finish

#### Scenario: Cancelling the finish

- **GIVEN** the finish dialog is open
- **WHEN** the developer presses Cancel or Escape
- **THEN** the dialog closes and the review is not finished

#### Scenario: Requesting a human review

- **GIVEN** the branch has a pull request the developer opened
- **WHEN** the developer ticks "Request human review" and presses Finish
- **THEN** the agent is told that the developer asked for a human review

#### Scenario: Choice remembered

- **GIVEN** the developer ticked "Request human review" the last time they finished a review
- **WHEN** they open the finish dialog again, in any review
- **THEN** the checkbox is ticked
- **AND** the first time the developer opens the dialog it is not ticked

#### Scenario: No pull request

- **GIVEN** the branch has no pull request
- **WHEN** the developer opens the finish dialog
- **THEN** the checkbox reads "Create pull request", with a hint that the agent opens a pull request for the branch after closing the review
- **AND** it is not ticked the first time

#### Scenario: Creating a pull request

- **GIVEN** the branch has no pull request
- **WHEN** the developer ticks "Create pull request" and presses Finish
- **THEN** the agent is told that the developer asked for a pull request, and not for a human review

#### Scenario: Each choice remembered on its own

- **GIVEN** the developer ticked "Create pull request" on a branch without a pull request
- **WHEN** they open the finish dialog on a branch with a pull request
- **THEN** "Request human review" shows its own last choice

#### Scenario: Sending after a finish

- **GIVEN** a finished review
- **WHEN** the developer sends a new batch
- **THEN** the review is no longer finished and the agent receives the batch the next time it waits

#### Scenario: Reopening a finished review

- **GIVEN** a review the developer finished with a human review request, and an agent that did not receive the finish
- **WHEN** the developer presses "Reopen review"
- **THEN** the review is no longer finished and no human review is requested
- **AND** the agent's next wait does not return finished

### Requirement: Someone else's pull request gets a review outcome

When someone other than the signed-in Azure DevOps user opened the pull request, the finish dialog SHALL offer "I approve", "I approve with comments" and "I have comments for the author" in place of the checkbox, with none chosen and a way to clear the choice. It SHALL say what the agent writes to the pull request for the chosen outcome. When the author is not known, the dialog SHALL treat the pull request as the developer's own.

#### Scenario: Someone else's pull request

- **GIVEN** the pull request was opened by a colleague
- **WHEN** the developer opens the finish dialog
- **THEN** the dialog offers "I approve", "I approve with comments" and "I have comments for the author", with none chosen
- **AND** it has no "Request human review" checkbox

#### Scenario: Giving an outcome

- **GIVEN** the finish dialog on a colleague's pull request
- **WHEN** the developer chooses "I approve with comments" and presses Finish
- **THEN** the dialog said that the agent posts the agreed comments, votes "Approved with suggestions" and completes the review on the team's tracker
- **AND** the agent is told that the developer approves with comments

#### Scenario: Clearing the outcome

- **GIVEN** the developer chose an outcome in the finish dialog
- **WHEN** they clear it and press Finish
- **THEN** the agent is told only that the review is finished

#### Scenario: Outcome not remembered

- **GIVEN** the developer chose "I approve" the last time they finished a review of a colleague's pull request
- **WHEN** they open the finish dialog on another colleague's pull request
- **THEN** no outcome is chosen

#### Scenario: Author not known

- **GIVEN** ExoCode cannot tell who the signed-in Azure DevOps user is
- **WHEN** the developer opens the finish dialog on a branch with a pull request
- **THEN** the dialog offers "Request human review"
