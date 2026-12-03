## ADDED Requirements

### Requirement: Conversation tab layout

Each Conversation section SHALL show an icon, its name and its count, and SHALL be shown only when it has something in it. When no section has anything, the tab SHALL say so in one sentence. When the tab is wide enough, Drafts and With the agent SHALL sit side by side, Drafts on the left. Each section SHALL open and close from its heading. Drafts and With the agent SHALL open and close together.

#### Scenario: Only sections with items

- **GIVEN** a review with 1 draft and 1 sent comment, and no explanations or agent replies
- **WHEN** the developer opens the Conversation tab
- **THEN** only the Drafts and With the agent sections are shown

#### Scenario: Nothing yet

- **GIVEN** the Conversation tab is shown and every section is empty
- **WHEN** the developer opens it
- **THEN** the tab shows one sentence saying comments, explanations and replies will show here

#### Scenario: Side by side

- **GIVEN** a monitor wide enough for two columns, with drafts and sent comments
- **WHEN** the developer presses "Send to agent"
- **THEN** the drafts leave the Drafts column on the left and show in the With the agent column on the right

#### Scenario: Close the pair

- **GIVEN** Drafts and With the agent both have items
- **WHEN** the developer clicks the Drafts heading
- **THEN** both sections close, leaving their headings
- **AND** clicking either heading opens both again

#### Scenario: Close one section

- **GIVEN** the Done section is shown
- **WHEN** the developer clicks its heading
- **THEN** only the Done section closes
