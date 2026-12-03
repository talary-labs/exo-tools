## MODIFIED Requirements

### Requirement: Kept fresh

ExoRelease SHALL read the repo's pipelines again on its own, often while a change in the repo is watched and less often
otherwise, and on Refresh. Only the session that opened ExoRelease SHALL read on its own; an ExoRelease started by
another session SHALL read nothing until the agent opens it there. ExoRelease SHALL keep the details of only the runs it
still shows, so a session that runs all day does not grow.

#### Scenario: A run finishes

- **GIVEN** the overview is open and a run is in progress
- **WHEN** the run finishes
- **THEN** the row shows the new state within about a minute, without a reload

#### Scenario: A session that never opened ExoRelease

- **GIVEN** a change is watched in one Claude session
- **WHEN** another Claude session runs for an hour without opening ExoRelease
- **THEN** that session's ExoRelease reads nothing from Azure DevOps

#### Scenario: A day of watching

- **GIVEN** a watched repo's pipelines run many times during a day
- **WHEN** ExoRelease reads them again
- **THEN** it keeps the details of the runs it shows now and lets go of the older ones
