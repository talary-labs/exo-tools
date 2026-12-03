## ADDED Requirements

### Requirement: A reply that asks something keeps its thread open

When the agent replies in a thread and asks to resolve it, the tool SHALL keep the thread open if the reply asks the
engineer a question, so the question does not fold away unseen. The agent SHALL be told that the thread stayed open
and why. Question marks inside code or links SHALL NOT count as a question.

#### Scenario: A question in a resolving reply

- **WHEN** the agent replies "Done. Should the retry also cover Prod?" and asks to resolve the thread
- **THEN** the thread stays open on the page, and the agent is told it stayed open because the reply asks something

#### Scenario: Code is not a question

- **WHEN** the agent replies "Done. It now uses `value ?? fallback`." and asks to resolve the thread
- **THEN** the thread is resolved
