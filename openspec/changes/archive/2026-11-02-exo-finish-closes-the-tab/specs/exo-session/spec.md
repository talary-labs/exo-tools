## MODIFIED Requirements

### Requirement: Finish ends the session's work

When the engineer confirms Finish, ExoRelease SHALL stop every watch of the session and read nothing more from Azure
DevOps, and ExoInvestigate SHALL keep its unfinished investigations saved for a later session. Drafts SHALL be sent
with the finish. The agent's wait SHALL return that the engineer finished, once; the watcher command SHALL end on it.
The page SHALL close its tab when the browser allows it, as ExoCode's Finish does. Until the agent closes the session, the page SHALL say the session is finished and Claude is wrapping up.

#### Scenario: Finish in ExoRelease

- **GIVEN** the session watches 3 changes
- **WHEN** the engineer presses Finish and confirms "Stop watching 3 changes and finish?"
- **THEN** every watch stops, the agent is told the engineer finished, and the header says "Finished. Claude is wrapping up."

#### Scenario: The tab closes

- **GIVEN** ExoRelease opened its page in a tab of its own
- **WHEN** the engineer finishes
- **THEN** the tab closes; in a tab the browser does not let the page close, the page stays and says it is finished

#### Scenario: Drafts go with it

- **GIVEN** the engineer has 2 drafts
- **WHEN** the engineer finishes
- **THEN** the agent gets the 2 comments marked as finished, and is not told a second time

#### Scenario: Finish in ExoInvestigate

- **GIVEN** an investigation is not finished
- **WHEN** the engineer finishes the session
- **THEN** the investigation stays saved, and a later session lists it under "From earlier sessions"
