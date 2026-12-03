# exo-design-ethos Specification

## Purpose
The promises every Exo tool keeps, today's and future ones: tools are built around what the engineer is doing, not
what they are looking at. The chat with the agent stays at the centre; a tool gives that chat eyes and hands. A new
tool is ready only when it meets every requirement here.

## Requirements

### Requirement: A tool serves one job, not one artefact

Each tool SHALL be named after, and built around, one job the engineer does with the agent, such as reviewing code,
making sure a change is released, or investigating an issue. It SHALL NOT be a viewer of one system's screens.

#### Scenario: Release job, not pipeline screen

- **GIVEN** an engineer wants to know whether their change reached production
- **WHEN** they open the release tool
- **THEN** it follows their change across every pipeline that carries it
- **AND** it does not ask them to find pipelines by name first

#### Scenario: A new tool states its job

- **WHEN** a new tool is proposed
- **THEN** its proposal names the job in one line, in the form "make sure a change is released, and the follow-ups are done"
- **AND** it names the artefact screen it replaces, in the form "not: checking a pipeline's status"

### Requirement: The chat stays at the centre

A tool SHALL extend the agent chat and never replace it. There SHALL be no chat panel inside a tool: the terminal is
the session's chat, and the tool's threads are part of the same conversation.

#### Scenario: A thread continues in the chat

- **GIVEN** the engineer started a thread on a stage in the page
- **WHEN** the agent answers in the chat and the engineer replies in the chat
- **THEN** the agent may also reply in the page thread
- **AND** neither side loses what the other said

#### Scenario: No chat box in a tool

- **WHEN** a tool's page is open
- **THEN** it offers threads on things it shows, and no free chat box of its own

### Requirement: Every tool starts from a session

A tool SHALL be opened by the agent from a chat session. One session SHALL be able to run several tools at once.

#### Scenario: The agent opens the tool

- **WHEN** the engineer asks the agent to track a change
- **THEN** the agent opens the release tool and gives the engineer the page address

#### Scenario: Two tools in one session

- **GIVEN** a session has the review tool open
- **WHEN** the agent also opens the release tool
- **THEN** both pages work side by side and their agent tools do not clash

### Requirement: Context flows both ways

What the engineer points at in a tool SHALL reach the agent as context, and what the agent does in a tool SHALL show
to the engineer live.

#### Scenario: The engineer points

- **GIVEN** the engineer selected a stage on the release map
- **WHEN** they tell the agent in the chat "why did this fail?"
- **THEN** the agent can read which stage "this" is, with its repo and local path

#### Scenario: The agent works

- **WHEN** the agent replies in a thread or a pipeline changes state
- **THEN** the open page shows it within seconds, without a reload

### Requirement: Work outlasts a session

A tool's state SHALL survive the end of the chat session and the end of the tool's process. A new session SHALL pick
up open work where the last one left it.

#### Scenario: A deploy outlasts the session

- **GIVEN** a change was being watched and the session ended before it reached production
- **WHEN** the engineer opens the release tool in a new session
- **THEN** the watch, its follow-ups and its threads are still there

#### Scenario: A plan is not lost to a long chat

- **GIVEN** the agent and the engineer agreed follow-ups for a watch
- **WHEN** the chat is long enough that old context is compacted
- **THEN** the follow-ups are still held by the tool and reach the agent when the outcome happens

### Requirement: No repo needed unless the job needs one

A tool SHALL NOT require a git repo unless its job is about one.

#### Scenario: An investigation outside a repo

- **WHEN** the engineer starts an investigation from a support case in a folder that is not a repo
- **THEN** the investigation tool opens and works

### Requirement: The tool reads; the human confirms anything that changes things

A tool SHALL only read from the systems it shows. An action that changes something outside the engineer's own working
copy SHALL wait for the engineer's confirm in the page. Reading and reporting SHALL run without a confirm.

#### Scenario: Reading runs on its own

- **WHEN** a watched stage fails
- **THEN** the agent may read its log and report the cause without asking

#### Scenario: Changing waits

- **GIVEN** the agent proposed "close task 1234" for when the change is released
- **WHEN** the change is released and the engineer has not confirmed the follow-up
- **THEN** the agent asks first and does not close the task

#### Scenario: Never approve

- **WHEN** a deployment waits for approval
- **THEN** no tool and no agent approves it; approval stays with a person in Azure DevOps

### Requirement: Honest state

A tool SHALL say plainly where things are, including when it does not know. It SHALL never show a partial result as
complete, and it SHALL say whether a message has reached the agent.

#### Scenario: Delivery is shown

- **WHEN** the engineer sends a comment
- **THEN** the thread says "waiting for the agent" until the agent takes it, then "agent has it"

#### Scenario: A read that failed

- **WHEN** a tool cannot read Azure DevOps
- **THEN** it says so with the reason and how to fix it, and keeps showing what it read last

### Requirement: Every message to the agent names where to act

Every message a tool gives the agent SHALL start with its context in one fixed form, including the local path, so the
agent acts in the right folder.

#### Scenario: Context header

- **WHEN** the engineer comments on a stage in a repo
- **THEN** the agent receives the comment after a line such as
  `repo: cargo-api · path: C:\src\cargo-api · branch: main · stage: Deploy to Prod (CI/CD · run 2026.10.23.4)`

### Requirement: One tool, one process, one owner

Each tool SHALL run as its own process with its own page and agent tools, release on its own version, and be owned by
one team. A fault in one tool SHALL NOT stop another.

#### Scenario: One tool fails

- **GIVEN** the review tool and the release tool are open
- **WHEN** the release tool stops
- **THEN** the review page and its agent tools keep working

### Requirement: Shared look, shared conversation

Every tool SHALL use the shared design language, the shared thread button, the shared Conversation tab and the shared
Session tab, so an engineer who knows one tool knows how to talk about anything in another.

#### Scenario: Same thread button everywhere

- **WHEN** the engineer hovers over a stage in the release tool or a code line in the review tool
- **THEN** the same speech bubble button appears at the top left of it

### Requirement: Every tool can be finished

Every tool SHALL have a Finish control in its header that ends the session's work in one step, as ExoCode's Finish
review does. It SHALL ask first, naming what it ends and any drafts it sends. Finishing SHALL end the tool's open
work, send the drafts, tell the agent once that the engineer is done, and stop everything the tool does on its own.
The agent SHALL then close the session and sum up in the chat where each item got to.

#### Scenario: Finish asks first

- **WHEN** the engineer presses Finish
- **THEN** the tool asks, naming what finishing ends, before it ends anything

#### Scenario: The agent wraps up

- **GIVEN** the engineer confirmed Finish
- **WHEN** the agent waits for feedback
- **THEN** it is told the engineer finished, closes the session, and sums up each item in the chat
