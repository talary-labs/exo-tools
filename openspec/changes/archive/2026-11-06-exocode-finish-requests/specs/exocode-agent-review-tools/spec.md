## ADDED Requirements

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
