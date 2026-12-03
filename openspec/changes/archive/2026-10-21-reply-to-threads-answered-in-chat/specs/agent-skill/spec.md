## ADDED Requirements

### Requirement: Threads answered in the chat get a reply

The skill SHALL tell the agent that when the developer answers a thread in the chat instead of on the page, the agent replies in that thread with the decision and what it changed. The agent SHALL resolve the thread only when the change fully fixes the comment, and SHALL NOT resolve it on someone else's pull request.

#### Scenario: Answer in the chat

- **GIVEN** the agent asked a question in a thread
- **WHEN** the developer answers it in the chat and the agent makes the change
- **THEN** the agent replies in the thread with the decision and the change
- **AND** the thread is resolved when the change fully fixes the comment

#### Scenario: Someone else's pull request

- **GIVEN** the developer is reviewing someone else's pull request
- **WHEN** the developer answers a thread in the chat
- **THEN** the agent replies in the thread and leaves it open
