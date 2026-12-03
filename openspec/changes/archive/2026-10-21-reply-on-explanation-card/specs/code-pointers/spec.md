## ADDED Requirements

### Requirement: Replying from the explanation card

Each step on an explanation card SHALL offer a Reply button on the right of its file and lines, when the step's lines did not change and the review is open. The reply SHALL start the same thread as a reply to the step's note in the diff. Once a step has a thread, the card SHALL show the thread under the step and SHALL NOT offer Reply again. A draft reply SHALL also be listed under Drafts. While there are drafts, the Explanations section SHALL offer "Send to agent" at its top, as Drafts does.

#### Scenario: Reply from the card

- **GIVEN** the Conversation tab shows a step on `src/a.cs` lines 40 to 52
- **WHEN** the developer presses Reply on the step, writes "Why three times?" and saves
- **THEN** a draft thread starts on `src/a.cs` lines 40 to 52 with that reply

#### Scenario: Reply shown under the step

- **GIVEN** the developer replied "Why three times?" to a step
- **WHEN** the developer opens the Conversation tab
- **THEN** the reply shows under the step on the card, and the step has no Reply button

#### Scenario: No reply on changed lines

- **GIVEN** a step marked "Lines changed"
- **WHEN** the developer views the card
- **THEN** the step has no Reply button

#### Scenario: Send from the Explanations section

- **GIVEN** the developer saved a draft reply to a step
- **WHEN** the developer opens the Conversation tab
- **THEN** the reply is listed under Drafts as well as under the step
- **AND** the Explanations section offers "Send to agent (1)" at its top
