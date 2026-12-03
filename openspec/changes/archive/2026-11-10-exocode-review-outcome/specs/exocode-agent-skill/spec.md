## MODIFIED Requirements

### Requirement: The skill covers someone else's pull request

The skill and the instructions ExoCode gives the agent when it connects SHALL tell the agent that, when the developer reviews a pull request or branch someone else wrote, the repo is read only: the agent shows the branch without checking it out, never changes, commits or pushes code, answers comments as discussion and leaves them open. Before it waits for comments, the agent SHALL put a walkthrough of the pull request on the page: a summary of what it changes and why, then steps through its main changes in reading order. It SHALL post to the pull request only the comments the developer asks it to post, and SHALL vote only for the review outcome the developer chose when finishing.

#### Scenario: A walkthrough first

- **GIVEN** the developer asks the agent to review a colleague's pull request in ExoCode
- **WHEN** the agent opens the review
- **THEN** the skill tells the agent to explain the pull request on the page, summary first, before it waits for comments

#### Scenario: A comment on a colleague's pull request

- **GIVEN** the developer reviews a colleague's pull request in ExoCode
- **WHEN** the developer sends a comment that questions a line
- **THEN** the skill tells the agent to answer the question without changing code and to leave the thread open

#### Scenario: Posting feedback

- **GIVEN** the developer reviews a colleague's pull request in ExoCode
- **WHEN** the developer asks the agent to post a point to the pull request
- **THEN** the skill tells the agent to post only the text the developer agreed, and not to vote

## ADDED Requirements

### Requirement: The skill completes the review with the chosen outcome

The skill and the instructions ExoCode gives the agent SHALL tell the agent that, when the finish carries `reviewOutcome`, it closes the review, then in this order: posts only the comments the developer agreed to post, sets the vote that matches the outcome, and completes the review the way the developer's team does. For the last step the agent SHALL use a skill that tracks pull request reviews, when one is installed, otherwise the developer's instructions or another skill, otherwise skip it.

#### Scenario: Approval

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished with `reviewOutcome: "approve"`
- **THEN** the agent closes the review, posts the agreed comments, votes Approved and completes the review with a skill that tracks pull request reviews, when one is installed

### Requirement: Comments for the author need comments

When the finish carries `reviewOutcome: "commentsForAuthor"` and the developer agreed no comments to post, the skill SHALL tell the agent to ask which comments to post before it completes the review.

#### Scenario: Comments for the author with none agreed

- **GIVEN** the finish carries `reviewOutcome: "commentsForAuthor"`
- **WHEN** the developer agreed no comments to post
- **THEN** the agent asks the developer which comments to post before it completes the review

### Requirement: The agent reports each step after the finish

After it acts on `requestHumanReview`, `createPullRequest` or `reviewOutcome`, the skill SHALL tell the agent to report one line per step: what it did, and whether the step is done, skipped or failed. When a step fails or the team's tracker refuses it, the agent SHALL give the message, stop, and SHALL NOT try another way without asking.

#### Scenario: The tracker refuses the outcome

- **GIVEN** the agent posted the comments and set the vote
- **WHEN** the team's tracker refuses to complete the review
- **THEN** the agent reports the first two steps as done, gives the tracker's message and stops

### Requirement: The agent offers to mark the review on the tracker

Before it opens someone else's pull request in ExoCode, the skill SHALL tell the agent to ask the developer whether to mark the pull request as being reviewed by them on the team's tracker, when a skill that does this is installed. The agent SHALL mark it only when the developer says yes.

#### Scenario: Marking the review

- **GIVEN** a skill that tracks pull request reviews is installed
- **WHEN** the developer asks the agent to review a colleague's pull request in ExoCode
- **THEN** the agent asks whether to mark the pull request as theirs on the tracker before it opens the review
- **AND** marks it only on yes

#### Scenario: No tracker

- **GIVEN** no skill that tracks reviews is installed
- **WHEN** the developer asks the agent to review a colleague's pull request
- **THEN** the agent opens the review without asking
