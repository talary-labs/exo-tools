## MODIFIED Requirements

### Requirement: Quick start guide

The page SHALL offer a Quick start button, marked with a question mark icon, in its header. It SHALL open a short guide that says the developer works with BranchView from the Claude chat, lists the main steps of a review in order, and shows the main page controls drawn as they look on the page, each with one line on what it does.

#### Scenario: Open the guide

- **WHEN** the developer clicks Quick start
- **THEN** a dialog shows the steps: open from the chat, comment, send to the agent, ask for an explanation, follow the agent, and finish
- **AND** it shows the Working tree and Committed buttons and the Whole Repo, Conversation and Pull Request tabs, each with what it does
- **AND** it lists the Conversation tab's sections: Explanations, Drafts, With the agent, Waiting for you and Done

#### Scenario: Close the guide

- **GIVEN** the guide is open
- **WHEN** the developer presses Esc
- **THEN** the guide closes

#### Scenario: Pictures do nothing

- **GIVEN** the guide is open
- **WHEN** the developer presses Tab
- **THEN** focus moves only between the guide's real controls, never to the pictures of page controls
