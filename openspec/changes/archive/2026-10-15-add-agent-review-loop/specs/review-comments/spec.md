# Spec Delta

## Purpose

Lets the developer write comments in a review's diff, keep them as drafts, send them to the agent in batches, talk them through in threads, and finish the review by approving it, with every comment staying attached to the code it was written on.

## ADDED Requirements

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

### Requirement: Approve ends the review loop

The system SHALL let the developer approve the review, and SHALL tell a waiting agent that the review is approved. Drafts that exist when the developer approves SHALL stay drafts and SHALL NOT be sent.

#### Scenario: Approving

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer presses "Approve"
- **THEN** the agent is told that the review is approved
- **AND** the page shows that the review was approved at the current branch commit

#### Scenario: Approving with drafts

- **GIVEN** two drafts that were not sent
- **WHEN** the developer presses "Approve"
- **THEN** the page asks the developer to confirm that the two drafts will not be sent
- **AND** after confirming, the review is approved and the drafts stay drafts

#### Scenario: Sending after approval

- **GIVEN** an approved review
- **WHEN** the developer sends a new batch
- **THEN** the review is no longer approved and the agent receives the batch the next time it waits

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

The system SHALL let the developer and the agent mark a thread as resolved and reopen it. A resolved thread SHALL fold down to one line that can be expanded.

#### Scenario: Developer resolves

- **WHEN** the developer resolves a thread
- **THEN** the thread folds down to one line showing its first words and that it is resolved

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
- **THEN** the thread cannot be resolved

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

The system SHALL keep threads, comments, their draft or sent state, resolved state, outdated state, the batches sent and the approval with the review, so they come back when the same review is opened again, and SHALL keep earlier viewed ticks when it upgrades a review saved by an earlier version.

#### Scenario: Reopening a review

- **GIVEN** a review with sent comments, an agent reply and a resolved thread
- **WHEN** the tool is restarted and the same review is opened
- **THEN** the comments, the reply and the resolved state are all shown as before

#### Scenario: Review saved by the earlier version

- **GIVEN** a review saved before comments existed, with 4 files ticked as viewed
- **WHEN** the review is opened
- **THEN** the 4 files are still ticked and the review has no comments
