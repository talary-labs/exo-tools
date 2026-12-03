## MODIFIED Requirements

### Requirement: The skill

The `exorelease` plugin SHALL carry a skill that tells the agent the loop: open, watch, propose follow-ups, wait in the
background, classify failures before any fix, never approve, ask before anything that changes things, report each item
in one line, and stop the watch when done. It SHALL tell the agent to close a work item with the state the team uses
for done (usually Closed, not Resolved), to read the work item type's states and ask when unsure, and to read a watch's
status before it tells the engineer where a change is. The server SHALL give the agent the same loop in short when it
connects.

#### Scenario: The agent connects

- **WHEN** the agent connects to the ExoRelease server
- **THEN** it reads the loop and the rules before its first call

#### Scenario: Closing a bug

- **GIVEN** a confirmed follow-up says to close bug 1234
- **WHEN** the agent does it
- **THEN** it sets the bug to the team's done state, such as Closed, not to Resolved
