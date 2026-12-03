## ADDED Requirements

### Requirement: The skill requests a human review when asked

The skill SHALL tell the agent, in both review loops, that when the finish carries `requestHumanReview: true` it closes the review, then requests a human review of the branch's pull request the way the developer's team does, and tells the developer how. The agent SHALL use a skill that tracks pull request reviews, when one is installed, otherwise the way the developer's instructions or another installed skill give, otherwise SHALL ask the developer.

#### Scenario: Human review requested

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished with `requestHumanReview: true`
- **THEN** the agent closes the review, requests the review with a skill that tracks pull request reviews, when one is installed and tells the developer

#### Scenario: No known way to request a review

- **GIVEN** no skill that tracks pull request reviews is installed and nothing in the developer's instructions or skills says how their team requests a review
- **WHEN** the finish asks for a human review
- **THEN** the agent asks the developer how their team requests a review and does only what they say

### Requirement: The skill opens a pull request when asked

The skill SHALL tell the agent, in both review loops, that when the finish carries `createPullRequest: true` it closes the review, then opens a pull request for the branch the way the developer's team does, and tells the developer in one line with its link. The agent SHALL use a skill that creates pull requests, when one is installed, otherwise the way the developer's instructions or another installed skill give, otherwise SHALL ask the developer.

#### Scenario: Pull request requested

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished with `createPullRequest: true`
- **THEN** the agent closes the review, opens the pull request with a skill that creates pull requests, when one is installed, and gives the developer its link
- **AND** it does not request a human review

### Requirement: A new pull request gets no human review request

When the finish carries `createPullRequest: true`, the skill SHALL tell the agent not to request a human review of the new pull request, because the AI reviewer comments on it first.

#### Scenario: Pull request opened

- **GIVEN** the finish asked for a pull request
- **WHEN** the agent has opened it
- **THEN** it does not request a human review

### Requirement: A failed request after the finish is reported

When requesting the human review or opening the pull request fails, the skill SHALL tell the agent to say so and what went wrong, give the developer the next step, and SHALL NOT try another way without asking.

#### Scenario: The pull request cannot be opened

- **GIVEN** the finish asked for a pull request
- **WHEN** opening it fails
- **THEN** the agent tells the developer what went wrong and the next step
- **AND** it does not try another way without asking
