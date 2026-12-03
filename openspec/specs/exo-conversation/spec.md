# exo-conversation Specification

## Purpose
How the engineer and the agent talk about anything a tool shows, the same way in every tool: a thread button on each
object, threads open under their object, one Conversation tab that lists every thread, drafts sent in batches, honest
delivery, and agent tools that keep each reply in its own context.

## Requirements

### Requirement: The thread button

Every object a tool lets the engineer talk about SHALL carry the same thread button at its top left. It SHALL show on
hover or keyboard focus, always on touch screens, and always once the object has a thread. Its look SHALL say the
state of the object's threads:

| State | Look |
| --- | --- |
| No thread yet | Speech bubble with a plus |
| Threads exist | Filled bubble with the message count |
| The agent replied and the engineer has not looked | A dot on the bubble |
| A sent message is waiting for the agent | A small clock on the bubble |

#### Scenario: Start a thread

- **GIVEN** a stage has no thread
- **WHEN** the engineer clicks its thread button
- **THEN** an editor opens directly under the stage's row, headed "New thread on" and the stage's name

#### Scenario: Waiting shows a clock

- **GIVEN** the engineer sent a comment on a stage
- **WHEN** the agent has not taken it yet
- **THEN** the stage's thread button shows a clock

#### Scenario: Open threads stay expanded

- **GIVEN** a stage has an open thread
- **WHEN** the page shows the stage
- **THEN** the thread shows expanded under it with its comments and a Reply button

### Requirement: Drafts go to the agent in batches

A new comment or reply SHALL be saved as a draft that the engineer can edit or delete. The engineer SHALL send every
draft at once with Send to agent; the agent then receives them as one batch.

#### Scenario: Send drafts

- **GIVEN** the engineer has two drafts on two stages
- **WHEN** they press Send to agent
- **THEN** both are sent together and the button's count goes back to zero

#### Scenario: Nothing to send

- **WHEN** there are no drafts
- **THEN** Send to agent is disabled

#### Scenario: A sent comment cannot change

- **GIVEN** a comment was sent
- **WHEN** the engineer looks at it
- **THEN** it offers no Edit or Delete

#### Scenario: Deleting the only draft removes the thread

- **GIVEN** a new thread holds only one draft
- **WHEN** the engineer deletes the draft
- **THEN** the thread is gone

### Requirement: Delivery is shown honestly

A sent comment SHALL say "Waiting for the agent" until the agent takes it, then "Agent has it".

#### Scenario: The agent takes the batch

- **GIVEN** the engineer sent a comment and it says "Waiting for the agent"
- **WHEN** the agent's wait for feedback returns it
- **THEN** the comment says "Agent has it" without a reload

### Requirement: The Conversation tab lists every thread

The Conversation tab SHALL list every thread of the session in four sections: Drafts and With the agent side by side,
then Waiting for you (the agent spoke last), then Done (finished threads the agent took part in). Drafts SHALL show in
file and line order; every other section SHALL show the thread with the newest comment first. Each thread SHALL carry
a snapshot of its object, so it reads on its own, and a link back to the object. Replies made in the tab and on the
page SHALL go to the same thread. The tab SHALL look the same in every tool, as it does in ExoCode: it SHALL use the
width of the page with the same margins, and the agent's mark SHALL show in Claude orange.

#### Scenario: Newest first

- **GIVEN** the agent resolved a thread in `src/z.cs`, after one in `src/a.cs`
- **WHEN** the engineer opens the Conversation tab
- **THEN** the `src/z.cs` thread is at the top of Done

#### Scenario: A reply from the tab

- **GIVEN** a thread on a stage shows in Waiting for you
- **WHEN** the engineer replies from the Conversation tab
- **THEN** the reply shows in the thread under the stage as well

#### Scenario: Back to the object

- **WHEN** the engineer clicks a thread's heading in the Conversation tab
- **THEN** the page opens the view that shows the thread's object

#### Scenario: Dismiss done threads

- **WHEN** the engineer presses Dismiss all in Done
- **THEN** those threads leave the Done list, and a newer comment brings a thread back

#### Scenario: Filter by context

- **GIVEN** the session works on two repos
- **WHEN** the engineer picks one repo in the tab's filter
- **THEN** only that repo's threads show, and each thread carries its repo's tag

#### Scenario: Same look in every tool

- **GIVEN** ExoCode and ExoRelease each have one thread with the agent
- **WHEN** the engineer opens the Conversation tab in each
- **THEN** both tabs start at the same margin, use the page's width, and show the With the agent heading with the
  agent's mark in Claude orange

### Requirement: Resolve and reopen

The engineer SHALL be able to resolve and reopen a thread once something in it was sent. A resolved thread SHALL fold
to one line and open again on click. A new reply SHALL reopen a resolved thread.

#### Scenario: Resolve folds

- **WHEN** the engineer resolves a thread
- **THEN** it folds to one line marked Resolved

### Requirement: Every thread belongs to one context

A thread SHALL belong to the context it was started in, such as a repo, for its whole life.

#### Scenario: Context fixed at start

- **GIVEN** a thread was started on a stage of repo A
- **WHEN** the engineer switches the page to repo B
- **THEN** the thread still belongs to repo A and still shows in repo A's views

### Requirement: The agent waits for feedback, grouped by context

The agent SHALL be able to wait, blocking, until the engineer sends comments or the tool has news for it. The answer
SHALL group comments and tool notices by context. Every group and every comment SHALL start with the context header:
the context's kind and name, its local path, its fixed facts, and the object the comment is on. A comment SHALL carry
the earlier messages of its thread. Each batch and notice SHALL reach the agent exactly once. While either the blocking
wait or the tool's watcher command runs, the page SHALL say the agent is waiting.

#### Scenario: Grouped feedback

- **GIVEN** the engineer sent two comments on repo A and one on repo B
- **WHEN** the agent waits for feedback
- **THEN** it receives "2 comments on A, 1 comment on B", each group headed with its repo and local path

#### Scenario: Nothing yet

- **WHEN** the agent waits and nothing arrives before its time runs out
- **THEN** it is told the wait is pending, with how many drafts are still open, and may wait again

#### Scenario: Once only

- **GIVEN** the agent received a batch
- **WHEN** it waits again
- **THEN** that batch does not come again

#### Scenario: Wait without blocking

- **WHEN** the agent runs the tool's watcher command in the background
- **THEN** the command ends with one line when something waits for the agent, and leaves it for the agent's wait to take

#### Scenario: The watcher counts as waiting

- **GIVEN** the agent runs the tool's watcher command in the background
- **WHEN** the engineer looks at the page
- **THEN** the page says the agent is waiting, and does not flicker while the watcher checks again

#### Scenario: The watcher stopped

- **GIVEN** the watcher command ended and the agent did not start it again
- **WHEN** a few seconds have passed
- **THEN** the page no longer says the agent is waiting

### Requirement: Replies go by thread, never to the wrong context

The agent SHALL reply by thread id. When the agent names the context it acts in, the tool SHALL refuse a reply to a
thread of another context and say why, changing nothing.

#### Scenario: Wrong context

- **GIVEN** a thread belongs to repo A
- **WHEN** the agent replies to it naming repo B
- **THEN** the reply is refused with a message naming repo A, and the thread is unchanged

#### Scenario: Reply and resolve

- **WHEN** the agent replies to a thread and asks to resolve it
- **THEN** the reply shows in the thread and the thread is resolved

### Requirement: The agent reads what the engineer points at

The agent SHALL be able to read what the engineer last selected on the page, with its context header.

#### Scenario: "This"

- **GIVEN** the engineer selected the Deploy to Prod stage
- **WHEN** the agent asks for the selection
- **THEN** it gets the stage's name, where it sits, and the header with the repo and local path

### Requirement: Only the engineer sets human statuses

The agent SHALL be able to resolve or reopen threads. Statuses that belong to the engineer, such as confirming a
follow-up or a finding, SHALL NOT be settable by the agent.

#### Scenario: The agent cannot confirm

- **WHEN** the agent tries to mark a follow-up done that the engineer has not confirmed and that changes things
- **THEN** it is refused and told to ask the engineer

### Requirement: Closing a session

The agent SHALL be able to close a tool's session when the engineer is done. A closed session's page SHALL take no more
comments and SHALL say it is closed. It SHALL offer no control that changes things, and an edit box open at the close
SHALL close.

#### Scenario: Closed

- **WHEN** the agent closes the session
- **THEN** the page header says "Session closed" and Send to agent is disabled

#### Scenario: An edit is open when the session closes

- **GIVEN** the engineer has the edit box of a follow-up open in ExoRelease
- **WHEN** the agent closes the session
- **THEN** the edit box closes and shows the follow-up as it was, and Refresh and "Not covered, reopen" are gone

### Requirement: A reply that asks something keeps its thread open

When the agent replies in a thread and asks to resolve it, the tool SHALL keep the thread open if the reply asks the
engineer a question, so the question does not fold away unseen. The agent SHALL be told that the thread stayed open
and why. Question marks inside code or links SHALL NOT count as a question.

#### Scenario: A question in a resolving reply

- **WHEN** the agent replies "Done. Should the retry also cover Prod?" and asks to resolve the thread
- **THEN** the thread stays open on the page, and the agent is told it stayed open because the reply asks something

#### Scenario: Code is not a question

- **WHEN** the agent replies "Done. It now uses `value ?? fallback`." and asks to resolve the thread
- **THEN** the thread is resolved
