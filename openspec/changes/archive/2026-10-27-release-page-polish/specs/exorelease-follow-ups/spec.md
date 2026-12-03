## MODIFIED Requirements

### Requirement: Follow-ups per outcome

A watch SHALL hold follow-ups for four outcomes: when any stage fails, when it is released, when an approval waits, and
when a stage is stuck. The agent SHALL propose follow-ups and say whether each changes things; the engineer SHALL be
able to add, edit, confirm and remove them on the page. A follow-up the engineer adds SHALL count as confirmed, so the
form to add one SHALL NOT ask whether it changes things.

#### Scenario: The agent proposes

- **WHEN** the agent proposes "Close task 1234 and raise the next pull request" for released, marked as changing things
- **THEN** the page lists it under "When it is released" as "Needs your confirm" with a green Confirm button

#### Scenario: Reading runs on its own

- **WHEN** the agent proposes "Read the failed log and find the cause" for failed, marked as not changing things
- **THEN** the page lists it as "Runs on its own"

#### Scenario: The engineer adds one

- **WHEN** the engineer adds a follow-up on the page
- **THEN** the form asks only for the outcome and what to do, and the follow-up counts as confirmed

#### Scenario: Unknown outcome

- **WHEN** the agent proposes a follow-up for an outcome that is not one of the four
- **THEN** it is refused, naming the four
