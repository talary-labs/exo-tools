## ADDED Requirements

### Requirement: Finish ends the review loop

The system SHALL let the developer finish the review, and SHALL send every draft with the finish so the agent handles those comments first. A waiting agent SHALL be told that the review is finished. Sending a new batch after a finish SHALL undo the finish.

#### Scenario: Finishing

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer presses "Finish review" with no drafts
- **THEN** the agent is told that the review is finished
- **AND** the page shows that the review was finished at the current branch commit

#### Scenario: Finishing with drafts

- **GIVEN** two drafts that were not sent
- **WHEN** the developer presses "Finish review"
- **THEN** the page asks "Send 2 drafts and finish?"
- **AND** after confirming, both drafts are sent to the agent with the finish

#### Scenario: Sending after a finish

- **GIVEN** a finished review
- **WHEN** the developer sends a new batch
- **THEN** the review is no longer finished and the agent receives the batch the next time it waits

## MODIFIED Requirements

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
- **THEN** the thread cannot be resolved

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

## REMOVED Requirements

### Requirement: Approve ends the review loop

**Reason**: Finish review replaces Approve, and sends drafts instead of leaving them behind.

**Migration**: See "Finish ends the review loop". Saved approvals open as finishes.
