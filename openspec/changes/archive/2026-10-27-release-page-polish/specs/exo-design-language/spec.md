## MODIFIED Requirements

### Requirement: GitHub Light first, the same six themes everywhere

Every tool SHALL open in the GitHub Light look and offer the same theme list in its header: System, GitHub Light,
GitHub Dark, VS Code Light, VS Code Dark, Azure DevOps Light and Azure DevOps Dark. A theme chosen in one tool SHALL
show in every Exo tool, including a page already open, as soon as the engineer comes back to it.

#### Scenario: Default look

- **GIVEN** the engineer never chose a theme and their system is in light mode
- **WHEN** they open any Exo tool
- **THEN** it shows in GitHub Light

#### Scenario: System follows the operating system

- **GIVEN** the theme is System
- **WHEN** the operating system switches to dark mode
- **THEN** the page switches to VS Code Dark without a reload

#### Scenario: One choice for all tools

- **GIVEN** the engineer chose Azure DevOps Dark in ExoCode
- **WHEN** they open ExoRelease
- **THEN** ExoRelease shows in Azure DevOps Dark

#### Scenario: An open page follows

- **GIVEN** ExoRelease is open in another browser tab
- **WHEN** the engineer picks GitHub Dark in ExoCode and goes back to the ExoRelease tab
- **THEN** ExoRelease shows in GitHub Dark without a reload

#### Scenario: No flash of the wrong theme

- **WHEN** a page loads
- **THEN** it shows in the chosen theme from its first paint

### Requirement: Colours carry one meaning each

Colours SHALL mean the same thing in every tool:

| Colour | Means |
| --- | --- |
| Red | Needs you. Only a failure or a block the engineer must act on |
| Amber | Waiting, for a person or for time, or a failure a later run covered: worth a look, nothing to do |
| Blue | In progress, and the Send action |
| Green | Done or passed, and the Finish and Confirm actions |
| Grey | Not started or not run |
| Purple | The agent: its name, its replies, its marks |
| Claude orange | The tool marks and the spark of the agent |

#### Scenario: A covered failure is not red

- **GIVEN** a stage failed and a later run with the same change passed it
- **WHEN** the map shows that stage
- **THEN** it is amber with a dashed ring, not red

#### Scenario: Confirm is green, Send is blue

- **WHEN** a page offers Send to agent and Confirm on a follow-up
- **THEN** Send to agent is a blue button and Confirm is a green button

#### Scenario: The agent is purple

- **WHEN** a thread shows a reply from the agent
- **THEN** the author tag "Agent" is purple

### Requirement: The status banner

A view that follows one thing SHALL open with one large banner that says where it is now in plain words, how long it
has been so, and the one action that moves it on, coloured by its level, with a large icon for its state that matches
the icon the view's key uses. Anything else that needs the engineer SHALL show as a red strip directly under the banner.

#### Scenario: Banner and strip

- **GIVEN** the change waits for approval to Prod and an infra pipeline failed at Dev
- **WHEN** the watch view opens
- **THEN** the amber banner reads "Waiting for approval to deploy to Prod" with the large waiting icon and an "Open
  approval in Azure DevOps" button
- **AND** a red strip under it says the infra pipeline failed at Dev and needs you

## ADDED Requirements

### Requirement: Every control has a tooltip

Every button, tab, link, drop-down, check box and other control SHALL show a tooltip on hover that says what it does or
what it shows, in plain words. A control whose label already says it all SHALL still have a tooltip that adds what
happens next.

#### Scenario: A tab

- **WHEN** the engineer hovers over the Pipelines tab in ExoRelease
- **THEN** a tooltip says what the tab shows

#### Scenario: A button

- **WHEN** the engineer hovers over Stop watching
- **THEN** a tooltip says the change will no longer be followed and the agent no longer told about it
