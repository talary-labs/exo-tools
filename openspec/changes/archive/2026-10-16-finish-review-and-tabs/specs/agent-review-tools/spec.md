## MODIFIED Requirements

### Requirement: Wait for feedback

The `wait_for_feedback` tool SHALL wait until the developer sends a batch or finishes the review, then return either the batch or the finish. A batch the developer sent with Finish review SHALL be marked `finished: true`, so the agent closes the review after handling it. When nothing arrives within the timeout (600 seconds unless the agent sets it) it SHALL return a pending result. While it waits it SHALL send progress notifications so the call stays open.

#### Scenario: Developer sends a batch

- **GIVEN** the agent is waiting for feedback on a review
- **WHEN** the developer sends three comments
- **THEN** the call returns status `feedback` with the three comments

#### Scenario: Developer approves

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
- **THEN** the agent has received at least one progress notification

#### Scenario: Agent cancels

- **GIVEN** the agent is waiting for feedback
- **WHEN** the agent cancels the call
- **THEN** the wait stops and no batch is marked as handed over

### Requirement: Review status

The `get_review_status` tool SHALL return how many changed files are ticked as viewed out of the total, how many drafts the developer has not sent, how many batches were sent and how many of them the agent has not received yet, how many threads are open, resolved and outdated, and whether the developer finished the review and whether it is closed.

#### Scenario: Developer is mid-review

- **GIVEN** a review with 5 of 12 files viewed, 2 drafts and 1 batch already handed to the agent
- **WHEN** the agent calls `get_review_status`
- **THEN** the result shows 5 of 12 viewed, 2 open drafts, 1 sent batch and 0 batches not yet received
