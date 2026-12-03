## MODIFIED Requirements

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

- **GIVEN** ExoBranch and ExoRelease are open in one session
- **WHEN** the engineer looks at the two pages
- **THEN** both headers show, in the same order and look, the tool mark and name, the drop-down of the session's work,
  the session summary, the theme list, the agent status and Send to agent

#### Scenario: A tool's own row

- **WHEN** the engineer opens a review in ExoBranch
- **THEN** a second row under the shared header shows the pull request, the branch, the base, the mode switch and how
  many files are viewed

## ADDED Requirements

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
