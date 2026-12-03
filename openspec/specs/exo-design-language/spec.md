# exo-design-language Specification

## Purpose
How every Exo tool looks and reads, so the tools feel like one product. ExoCode set the language; every later tool
takes it from the shared page package and adds only what its job needs. The visual reference with colour values and
parts is `docs/design/exo-design-language.md`.

## Requirements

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

### Requirement: Environments are one blue, darker toward Prod

Any tool that shows environments SHALL draw Dev in light blue, Staging in mid blue and Prod in deep navy, the same in
every tool, and SHALL line the same environment up when it shows several pipelines or services.

#### Scenario: Bands line up

- **WHEN** the release map shows three pipelines
- **THEN** each pipeline's Prod stages sit in the one Prod band

### Requirement: The page frame is the same in every tool

Every page SHALL have the same frame: a header with the tool mark and name, the context switcher, a short summary of
the session, the theme list, the agent status and the Send to agent button with its draft count; then a tab bar with an
icon on every tab, the Session tab first and the Conversation tab last; then the tool's content. The header SHALL look
and behave the same in every tool. A tool MAY add a second header row of its own under it, and MAY add its own buttons
after Send to agent.

#### Scenario: Tab order

- **WHEN** the engineer opens ExoRelease
- **THEN** the tabs read Session, Pipelines, Conversation, each with an icon

#### Scenario: Agent status in the header

- **WHEN** the agent is waiting for feedback
- **THEN** the header says "Agent is waiting" with a coloured dot
- **AND** when it is not, and nothing sent waits for it, the header says "Agent is not waiting"

#### Scenario: Same header in every tool

- **GIVEN** ExoCode and ExoRelease are open in one session
- **WHEN** the engineer looks at the two pages
- **THEN** both headers show, in the same order and look, the tool mark and name, the drop-down of the session's work,
  the session summary, the theme list, the agent status and Send to agent

#### Scenario: A tool's own row

- **WHEN** the engineer opens a review in ExoCode
- **THEN** a second row under the shared header shows the pull request, the branch, the base, the mode switch and how
  many files are viewed

### Requirement: Icons on tabs and buttons

Tabs and main buttons SHALL carry small line icons in the style of GitHub's Octicons, taken from the shared set. Each
tool SHALL have a mark in the shared frame: a rounded square in Claude orange with a white symbol of the job and the
agent's spark.

#### Scenario: Tool mark

- **WHEN** a tool's page or browser tab shows
- **THEN** it shows the tool's mark in Claude orange

### Requirement: Plain words

Every text a tool shows SHALL be plain, short and direct, with one idea per sentence: "Waiting for approval to deploy
to Prod", not "Approval pending (env: prd)". Banners and status lines SHALL say where things are and what moves them on.

#### Scenario: Status line

- **WHEN** a watched change waits for approval
- **THEN** its status reads "Waiting for approval to deploy to Prod"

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

### Requirement: Things that need you come first

Every list of things SHALL put what needs the engineer first, then what waits, then what is in progress, then what is
done.

#### Scenario: Pipelines order

- **WHEN** the repo overview lists pipelines
- **THEN** a failed pipeline is above a waiting one, which is above a passed one

### Requirement: Threads sit with what they are about

The thread button SHALL sit at the top left of every object a tool lets the engineer talk about. An open thread SHALL
show expanded directly under its object, with its comments and reply box. There SHALL be no separate thread rail. A
resolved thread SHALL fold to one line.

#### Scenario: Thread under a stage

- **GIVEN** a stage on the release map has an open thread
- **WHEN** the map shows
- **THEN** the thread shows expanded under that pipeline's row, labelled with the stage

### Requirement: Markdown in every comment

Comments, agent replies and agent notes SHALL render Markdown as Azure DevOps renders it in pull requests: tables, task
lists, strikethrough and bare links, and no raw HTML.

#### Scenario: A table in a reply

- **WHEN** the agent replies with a Markdown table
- **THEN** the thread shows it as a table

### Requirement: The keyboard reaches everything

Every action SHALL be reachable with the keyboard. Ctrl+Enter (Cmd+Enter on macOS) SHALL save a comment and Escape
SHALL cancel it. The thread button SHALL show when its object has keyboard focus.

#### Scenario: Save a comment

- **GIVEN** the engineer is writing a comment
- **WHEN** they press Ctrl+Enter
- **THEN** the comment is saved as a draft

### Requirement: The agent status

Every tool SHALL show the agent's status in the header with a coloured dot and one of five values: Closed, Agent is
waiting, Agent is working, Sent, not taken yet, and Agent is not waiting, the first that holds in that order. A tool MAY
name what was closed, such as "Review closed". Clicking the status SHALL open a panel that lists every value with its
meaning and marks the current one.

#### Scenario: Waiting through the watcher

- **GIVEN** the agent runs the tool's watcher in the background
- **WHEN** the engineer looks at the header
- **THEN** it says "Agent is waiting"

#### Scenario: Sent before the agent takes it

- **GIVEN** the agent is not waiting
- **WHEN** the engineer sends a comment
- **THEN** the header says "Sent, not taken yet"

#### Scenario: The agent takes it

- **GIVEN** the engineer sent a comment
- **WHEN** the agent takes it and has not started waiting again
- **THEN** the header says "Agent is working"

#### Scenario: What each value means

- **WHEN** the engineer clicks the agent status in ExoRelease
- **THEN** a panel lists the five values with their meanings and marks the current one:
  - Closed: the agent closed this work, or another agent session took it over. The page takes no more comments.
  - Agent is waiting: the agent is waiting for you. What you send reaches it at once.
  - Agent is working: the agent took what you sent and is working on it. It replies in the threads.
  - Sent, not taken yet: what you sent waits in a queue. The agent takes it when it next checks.
  - Agent is not waiting: the agent is not waiting now. It may be busy with other work. What you send waits until it
    next checks.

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
