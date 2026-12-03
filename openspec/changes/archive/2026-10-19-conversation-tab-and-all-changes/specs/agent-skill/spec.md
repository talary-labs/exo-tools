## ADDED Requirements

### Requirement: The agent reports each comment's outcome in the chat

The skill and the server instructions SHALL tell the agent, after it handled a batch, to give the developer in the chat one short line per comment: what the comment asked, what the agent did, and whether the thread is resolved or waits for the developer. Comments that need the developer's decision SHALL come last, with what the developer must do.

#### Scenario: Batch of three comments

- **GIVEN** the agent fixed two comments and asked a question on the third
- **WHEN** it has replied to the three threads
- **THEN** it writes three short lines in the chat, one per comment, with the two fixes marked resolved
- **AND** the line for the question says what the developer must decide
