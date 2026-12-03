## ADDED Requirements

### Requirement: The agent checks the pull request before saying not posted

The skill SHALL tell the agent to call a reply a draft or "not posted" only after it checked that the pull request does not already have it. When a command the agent ran wrote to the pull request, even in part or after the developer stopped it, the skill SHALL tell the agent to find out which threads it changed and tell the developer.

#### Scenario: Command stopped part way

- **GIVEN** a command the agent ran posted replies to some pull request threads before the developer stopped it
- **WHEN** the agent writes about those threads
- **THEN** the agent tells the developer which threads the command changed
- **AND** the agent does not call those replies "not posted"
