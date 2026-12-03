## ADDED Requirements

### Requirement: Quick start guide

The page SHALL offer a Quick start button in its header. It SHALL open a short guide that says the developer works with BranchView from the Claude chat, lists the main steps of a review in order, and shows each main page control with one line on what it does.

#### Scenario: Open the guide

- **WHEN** the developer clicks Quick start
- **THEN** a dialog shows the steps: open from the chat, comment, send to the agent, ask for an explanation, follow the agent, and finish
- **AND** it shows Working tree, Committed, Whole Repo, Comments, Pull Request and `?`, each with what it does

#### Scenario: Close the guide

- **GIVEN** the guide is open
- **WHEN** the developer presses Esc
- **THEN** the guide closes

### Requirement: Large diffs wait for a click

The page SHALL NOT build or draw a diff whose longer side has more than 2,000 lines until the developer asks for it. It SHALL show the line count and a Load diff button instead. The choice SHALL last for that file until the page reloads.

#### Scenario: Large diff

- **GIVEN** a changed file whose branch side has 3,005 lines
- **WHEN** the developer opens it
- **THEN** the page shows "Large diff (3,005 lines)" and a Load diff button, and no diff

#### Scenario: Load diff

- **GIVEN** the large diff message for a file
- **WHEN** the developer clicks Load diff, opens another file and comes back
- **THEN** the diff shows both times without asking again

#### Scenario: All changes

- **GIVEN** the All changes view and a file with a large diff
- **WHEN** the file comes near the screen
- **THEN** it shows the large diff message in place of its diff

### Requirement: Long lines scroll sideways

The diff SHALL keep each line on one row and scroll sideways when a line is wider than the view, in both layouts. In the side by side layout both sides SHALL scroll together. Line numbers and threads SHALL stay in place while the code scrolls.

#### Scenario: Long line

- **GIVEN** a diff with a line wider than the view
- **WHEN** the developer scrolls the diff sideways
- **THEN** the code moves and the line numbers and threads do not

#### Scenario: Selecting lines side by side

- **GIVEN** the side by side layout
- **WHEN** the developer drags over line numbers 4 to 8
- **THEN** lines 4 to 8 show the selection highlight and the new comment names lines 4 to 8

### Requirement: Explanation load errors are shown

The page SHALL tell the developer when the explanations cannot be loaded, and SHALL clear the message when they load again.

#### Scenario: Load fails

- **GIVEN** the server fails when the page asks for the explanations
- **WHEN** the page loads them
- **THEN** the page shows "Could not load the explanations"

### Requirement: Opening an explanation focuses it once

Opening an explanation from the pointer bar SHALL show and highlight its card on the Conversation tab, also when the card arrives after the click. Later visits to the tab SHALL NOT scroll to it or highlight it again.

#### Scenario: Card arrives late

- **GIVEN** the developer clicks Open before the new explanation has loaded
- **WHEN** the explanation arrives
- **THEN** its card scrolls into view and is highlighted

#### Scenario: Later visit

- **GIVEN** an explanation was opened and shown
- **WHEN** the developer leaves the Conversation tab and comes back
- **THEN** the tab does not scroll to the card or highlight it
