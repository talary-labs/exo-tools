# exorelease-pipelines Specification

## Purpose
Show every pipeline of a repo in one place, found from the repo itself rather than by searching names, with the ones
that need the engineer first. This is the Repo pipelines tab, for questions about the repo; the watch page is
ExoRelease's main page, for one change.

## Requirements

### Requirement: Open ExoRelease for a repo

ExoRelease SHALL open for any folder inside an Azure DevOps git repo, find the repo from its origin, and add it to the
session as a context named after the repo, with its local path and default branch. Every worktree of one Azure DevOps repo SHALL be the same repo in the session,
with the folder it was last opened from as its local path. The repo's pipelines SHALL show on
their own Repo pipelines tab, apart from the watch page.

#### Scenario: Open from a folder

- **WHEN** the agent opens ExoRelease with a folder inside the Contoso.Crews.Boarding repo
- **THEN** the page opens on the repo's watch page, and its Repo pipelines tab lists the repo's pipelines
- **AND** the agent gets the page address and the repo's context header

#### Scenario: Not Azure DevOps

- **WHEN** the folder's repo has no Azure DevOps origin
- **THEN** ExoRelease says the repo is not an Azure DevOps repo and names its origin

#### Scenario: Not a repo

- **WHEN** the folder is not inside a git repo
- **THEN** ExoRelease says the folder is not inside a git repo

#### Scenario: Two worktrees of one repo

- **GIVEN** the session opened Contoso.Cargo.Inspection from the worktree `248593-behaviour`
- **WHEN** the agent opens ExoRelease from the worktree `253114-retire-application-insights` of the same repo
- **THEN** the session still has one Contoso.Cargo.Inspection, with the second worktree as its local path

### Requirement: Every pipeline of the repo, by repo

ExoRelease SHALL list every pipeline whose definition lives in the repo, whatever its name or folder.

#### Scenario: Pipelines with other names

- **GIVEN** the repo has a pipeline named "Crew Match Job" in another folder
- **WHEN** the overview shows
- **THEN** that pipeline is listed with the others

### Requirement: One row per pipeline, its newest run as stage chips

Each row SHALL show the pipeline's name and kind (CI/CD, PR validation, Infra or Scheduled), its newest run on the
default branch (or its newest run when it never ran there) with a link to it, the run's stages as chips, and its state in
plain words. A pipeline's name SHALL leave out the repo's name in front of it, here and on the map. Stages that deploy
to an environment SHALL keep their environment's blue ring. Passed chips carry a tick, failed chips are red with a
cross.

#### Scenario: Waiting for approval

- **GIVEN** a pipeline's newest run waits for approval to deploy to Production
- **WHEN** the overview shows it
- **THEN** its state reads "Waiting for approval to deploy to Prod"

#### Scenario: Failed

- **GIVEN** a pipeline's newest run failed at Build
- **WHEN** the overview shows it
- **THEN** its state reads "Failed at Build. Not covered." in red

#### Scenario: Name without the repo

- **GIVEN** the repo Contoso.Cargo.Inspection has the pipeline "Contoso.Cargo.Inspection - CICD"
- **WHEN** the overview and the map show it
- **THEN** it is named "CICD"

### Requirement: What needs you comes first

Rows SHALL be ordered needs you, waiting, in progress, done, then by name. A filter SHALL show only the rows that need
the engineer, with their count.

#### Scenario: Filter

- **WHEN** the engineer picks "Needs you"
- **THEN** only failed and stuck pipelines show

### Requirement: Someone else's pull request does not need you

A PR validation pipeline's newest run belongs to whoever raised that pull request. Its row SHALL say which pull request
it ran for and SHALL never count as needing the engineer.

#### Scenario: Another engineer's PR failed

- **GIVEN** the newest PR validation run is for PR 101601 and failed at Build
- **WHEN** the overview shows it
- **THEN** its state reads "Latest PR 101601: Failed at Build. Not covered."
- **AND** it does not count in "Needs you"

### Requirement: Watch from the overview

A row SHALL offer Watch, which starts tracking that run's commit (as its pull request when the commit merged one), and
SHALL offer Open map instead when a watched change already runs through that pipeline. Both SHALL open the watch page.
PR validation rows SHALL NOT offer Watch.

#### Scenario: Watch a run

- **WHEN** the engineer presses Watch on the CI/CD row
- **THEN** ExoRelease watches that run's commit and opens its watch page

### Requirement: Threads on pipelines

Each row SHALL carry the thread button, so the engineer can ask the agent about a pipeline.

#### Scenario: Ask about a pipeline

- **WHEN** the engineer starts a thread on the App Config row and sends it
- **THEN** the agent receives it headed with the repo, its local path and "pipeline: Contoso.Crews.Boarding - App Config"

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
