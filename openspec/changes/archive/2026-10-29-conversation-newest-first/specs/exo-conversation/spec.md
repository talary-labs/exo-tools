## MODIFIED Requirements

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
