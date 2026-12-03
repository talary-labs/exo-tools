## ADDED Requirements

### Requirement: The skill covers someone else's pull request

The skill and the server instructions SHALL tell the agent that, when the developer reviews a pull request or branch someone else wrote, the repo is read only: the agent shows the branch without checking it out, never changes, commits or pushes code, answers comments as discussion and leaves them open. It SHALL post to the pull request only the comments the developer asks it to post, and never vote.

#### Scenario: A comment on a colleague's pull request

- **GIVEN** the developer reviews a colleague's pull request in BranchView
- **WHEN** the developer sends a comment that questions a line
- **THEN** the skill tells the agent to answer the question without changing code and to leave the thread open

#### Scenario: Posting feedback

- **GIVEN** the developer reviews a colleague's pull request in BranchView
- **WHEN** the developer asks the agent to post a point to the pull request
- **THEN** the skill tells the agent to post only the text the developer agreed, and not to vote
