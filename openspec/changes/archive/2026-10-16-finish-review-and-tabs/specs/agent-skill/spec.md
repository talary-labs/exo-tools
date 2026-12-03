## MODIFIED Requirements

### Requirement: The skill describes the review loop

The repo SHALL contain a Claude Code skill that tells the agent to: open the review, wait for feedback, fix and commit for each batch, reply to every comment in the batch, refresh the review, wait again, and, once the developer finished the review, close it and report.

#### Scenario: Batch of comments

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns a batch of three comments
- **THEN** the skill tells it to fix and commit, reply to each of the three threads, refresh the review and wait again

#### Scenario: Approved

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished, or a batch marked `finished: true` after the agent replied to it
- **THEN** the skill tells it to stop the loop, close the review and report to the developer

#### Scenario: Pending

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns pending
- **THEN** the skill tells it to wait again without asking the developer

### Requirement: The agent connection states the loop

The agent connection SHALL state a short form of the review loop in its server instructions, so an agent without the skill still learns the loop.

#### Scenario: Agent without the skill

- **WHEN** an MCP client connects to `branchview`
- **THEN** the server instructions name the tools in loop order and say to close the review and stop once the developer finished it
