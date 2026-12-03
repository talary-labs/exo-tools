## MODIFIED Requirements

### Requirement: Opening a review for a live session

The open review tool SHALL accept a mode (working tree or committed), and SHALL return the command the agent runs in the background to be told about new feedback. The agent instructions SHALL tell the agent to leave the mode out in both loops, and never to make a branch to use as the base.

#### Scenario: Open in working tree mode

- **GIVEN** the agent is chatting with the developer on the checked-out branch
- **WHEN** the agent opens a review without a mode
- **THEN** the review opens in working tree mode
- **AND** the result names the mode and gives the background watch command for this review

#### Scenario: Agent instructions describe both loops

- **WHEN** an agent connects to the BranchView server
- **THEN** the server instructions describe the pre-merge loop and the live companion loop, and say that in the live loop the agent commits only when the developer asks
- **AND** they tell the agent to leave the mode out in both loops
