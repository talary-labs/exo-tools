## MODIFIED Requirements

### Requirement: Long lines scroll sideways

The diff SHALL keep each line on one row and scroll sideways when a line is wider than the view, in both layouts. In the side by side layout both sides SHALL scroll together. When a line is wider than its side, each side SHALL show a horizontal scroll bar that stays at the bottom of the view, even when the file is longer than the view; scrolling either bar SHALL move both sides. Line numbers and threads SHALL stay in place while the code scrolls.

#### Scenario: Long line

- **GIVEN** a diff with a line wider than the view
- **WHEN** the developer scrolls the diff sideways
- **THEN** the code moves and the line numbers and threads do not

#### Scenario: Scroll bars stay in view

- **GIVEN** a long file shown side by side, with a line wider than its side
- **WHEN** the developer looks at the top of the file
- **THEN** a horizontal scroll bar shows under each side at the bottom of the view, and dragging one moves both sides

#### Scenario: Selecting lines side by side

- **GIVEN** the side by side layout
- **WHEN** the developer drags over line numbers 4 to 8
- **THEN** lines 4 to 8 show the selection highlight and the new comment names lines 4 to 8
