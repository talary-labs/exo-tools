## MODIFIED Requirements

### Requirement: Conversation tab

The Conversation tab SHALL list, in this order: Explanations, newest first; Drafts, the comments not yet sent, with a "Send to agent (N)" button; With the agent, open threads where the developer's sent comment is last; Waiting for you, open threads where the agent's reply is last; and Done, resolved threads with an agent reply. Each thread item SHALL show its file and lines, which open the lines when picked, and the whole thread with the same controls as in the diff.

#### Scenario: Explanation card

- **GIVEN** the agent explained "How retries work" in 2 steps
- **WHEN** the developer opens the Conversation tab
- **THEN** the Explanations section shows a card with the title, the summary, and each step's file and lines, code and note
- **AND** picking a step opens its lines

#### Scenario: Dismiss from the card

- **GIVEN** the Conversation tab shows an explanation
- **WHEN** the developer presses Dismiss on its card
- **THEN** the card is gone and its step notes are gone from the diff

#### Scenario: Drafts before sending

- **GIVEN** 2 drafts in `src/a.cs` and 1 draft in `src/b.cs`
- **WHEN** the developer opens the Conversation tab
- **THEN** the Drafts section lists the 3 drafts with "Send to agent (3)"
- **AND** pressing it sends the 3 drafts as one batch

#### Scenario: Sent, not yet answered

- **GIVEN** the developer saved a draft on `src/a.cs` and pressed "Send to agent (1)"
- **WHEN** the agent has not replied yet
- **THEN** the Conversation tab is still shown
- **AND** the thread is listed under "With the agent"

#### Scenario: Agent answered

- **GIVEN** the agent replied to a comment on `src/a.cs` lines 10 to 12 and left the thread open
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed under "Waiting for you" with the agent's reply
- **AND** picking it opens `src/a.cs` at lines 10 to 12

#### Scenario: Agent resolved

- **GIVEN** the agent fixed a comment and resolved its thread
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed under "Done"

#### Scenario: Azure DevOps thread

- **GIVEN** the agent replied in an Azure DevOps thread
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed with the Azure DevOps mark

#### Scenario: Same controls as in the diff

- **GIVEN** a draft and an open thread the agent replied in
- **WHEN** the developer opens the Conversation tab
- **THEN** the draft has Edit and Delete, and the agent's thread has Reply and Resolve, as they have in the diff
