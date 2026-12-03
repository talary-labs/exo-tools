## MODIFIED Requirements

### Requirement: The runs that carry the change

A watch SHALL include the newest validation run of the change's pull request, and every run of the repo's pipelines
whose commit is the change or contains it. When the watch was started from a commit, the pull request SHALL be the one
the merge commit's message names. A pipeline's first such run is its lane. Later runs that also carry the change SHALL
NOT get lanes of their own: they SHALL be named on their pipeline's lane, such as "Also in 1.0.127, 1.0.128", each with
its state and a link. Scheduled runs SHALL NOT join a watch, because they pick up whatever is on the branch. Pipelines
that did not run for the change SHALL NOT appear. Once the pull request merged, a run of any pipeline in the project
that a carrying run started through a pipeline trigger SHALL carry the change too, and so SHALL the runs that run
started, even when the pipeline lives in another repo.

#### Scenario: A later run carries the change

- **GIVEN** CICD run 1.0.125 released the change and runs 1.0.127 and 1.0.128 carry it too
- **WHEN** the map shows
- **THEN** the CICD lane shows run 1.0.125's stages and the line "Also in 1.0.127, 1.0.128"

#### Scenario: A run that does not carry the change

- **WHEN** a run is for a commit that does not contain the change
- **THEN** it is not on the map

#### Scenario: Nothing yet

- **WHEN** no pipeline has picked up the change
- **THEN** the map says so and fills in as runs start

#### Scenario: Watched from the merge commit

- **GIVEN** the engineer watched commit 4e9e582, "Merge pull request 111456 from campaign/246676-pr-spn into main"
- **WHEN** the map shows
- **THEN** its first lane is the PR validation run for pull request 111456, ending in "Merged"
- **AND** the banner names PR 111456

#### Scenario: Pipelines that did not run

- **GIVEN** the repo's App Settings pipeline did not run for the change
- **WHEN** the map shows
- **THEN** that pipeline is not on the map and not named under it

#### Scenario: A pipeline in another repo that the change's run started

- **GIVEN** pull request 114473 merged and its CICD run 1.0.130 completed
- **AND** that run's completion started the Contoso.Platform.Deploy pipeline of another repo, whose run started its tests
- **WHEN** the map shows
- **THEN** Contoso.Platform.Deploy and its tests each have a lane with their run's stages

## ADDED Requirements

### Requirement: The header lists the watched changes

The header's drop-down SHALL list each change the session watches, named by its pull request and title, such as
"PR 114473 · Point the SLO alerts at ADX", under the name of its repo, with the change's level. Picking one SHALL show
that change on the Change tab. A repo of the session with nothing watched SHALL be one entry of its own. A repo whose
watches all stopped SHALL leave the session's list until the agent opens it again.

#### Scenario: Changes in two repos

- **GIVEN** the session watches PR 114473 in Contoso.Cargo.Inspection and PR 114269 in Contoso.Cargo.Contracts
- **WHEN** the engineer opens the drop-down
- **THEN** it lists PR 114473 under Contoso.Cargo.Inspection and PR 114269 under Contoso.Cargo.Contracts
- **AND** picking PR 114269 shows its map on the Change tab

#### Scenario: Every watch of a repo stopped

- **GIVEN** an earlier run of the session stopped every watch of Contoso.Cargo.Inspection
- **WHEN** the engineer opens ExoRelease
- **THEN** the drop-down and the Session tab do not list Contoso.Cargo.Inspection
- **AND** it shows again once the agent opens ExoRelease for that repo
