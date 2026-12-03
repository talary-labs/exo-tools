## ADDED Requirements

### Requirement: Withdrawing a step reply

When the developer deletes the draft of a reply to an explanation step and no other comment of theirs is left in it, the reply's thread SHALL be removed and the step SHALL show its note again and accept a new reply.

#### Scenario: Draft deleted

- **GIVEN** the developer replied to a step and saved the reply as a draft
- **WHEN** they delete the draft
- **THEN** the thread is gone and the step's note shows under its lines again
- **AND** the developer can reply to the step again
