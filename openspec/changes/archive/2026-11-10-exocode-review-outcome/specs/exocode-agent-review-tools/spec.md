## ADDED Requirements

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
