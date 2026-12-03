## ADDED Requirements

### Requirement: The skill states the explanation limit

The skill SHALL tell the agent that a review keeps at most 20 explanations, that only the developer can dismiss them, and to ask the developer to dismiss the ones they are done with when the limit is reached.

#### Scenario: Limit reached

- **GIVEN** a review holds 20 explanations
- **WHEN** the agent's next explanation is refused for the limit
- **THEN** the skill tells the agent to ask the developer to dismiss explanations they are done with
