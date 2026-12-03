## MODIFIED Requirements

### Requirement: The Conversation tab lists every thread

The Conversation tab SHALL list every thread of the session in four sections: Drafts and With the agent side by side,
then Waiting for you (the agent spoke last), then Done (finished threads the agent took part in). Each thread SHALL
carry a snapshot of its object, so it reads on its own, and a link back to the object. Replies made in the tab and on
the page SHALL go to the same thread. The tab SHALL look the same in every tool, as it does in ExoBranch: it SHALL use
the width of the page with the same margins, and the agent's mark SHALL show in Claude orange.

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

- **GIVEN** ExoBranch and ExoRelease each have one thread with the agent
- **WHEN** the engineer opens the Conversation tab in each
- **THEN** both tabs start at the same margin, use the page's width, and show the With the agent heading with the
  agent's mark in Claude orange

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
