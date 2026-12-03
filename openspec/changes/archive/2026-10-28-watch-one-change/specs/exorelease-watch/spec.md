## MODIFIED Requirements

### Requirement: Watch a change

ExoRelease SHALL watch a change given as a pull request, active or completed, or, when there is no pull request, as a
commit or the repo's checked-out commit. A commit that merged a pull request SHALL be watched as that pull request.
ExoRelease SHALL NOT watch a branch, because its tip moves. A change already watched in the repo SHALL NOT be watched
twice. A watch of a pull request SHALL be named after the pull request's title; a watch of a commit after its message.

#### Scenario: Watch a pull request

- **WHEN** the agent watches completed pull request 112630
- **THEN** ExoRelease watches the commit that pull request merged, named after the pull request's title

#### Scenario: Watch an active pull request

- **GIVEN** pull request 112852 is active, with its validation run going
- **WHEN** the agent watches it
- **THEN** the watch shows the validation run and says the pull request is not merged yet

#### Scenario: A merge commit is its pull request

- **GIVEN** commit 432521e is the merge of pull request 112630
- **WHEN** the agent watches commit 432521e
- **THEN** the watch is of pull request 112630, with its validation run as the first lane

#### Scenario: The same pull request twice

- **GIVEN** pull request 112630 is watched
- **WHEN** the agent watches its merge commit
- **THEN** ExoRelease returns the existing watch

#### Scenario: Unknown commit

- **WHEN** the agent asks to watch a short commit id git does not know
- **THEN** ExoRelease says git does not know it and asks for a fetch or the full id

### Requirement: The runs that carry the change

A watch SHALL include the newest validation run of the change's pull request, and every run of the repo's pipelines
whose commit is the change or contains it. When the watch was started from a commit, the pull request SHALL be the one
the merge commit's message names. A pipeline's first such run is its lane. Later runs that also carry the change SHALL
NOT get lanes of their own: they SHALL be named on their pipeline's lane, such as "Also in 1.0.127, 1.0.128", each with
its state and a link. Scheduled runs SHALL NOT join a watch, because they pick up whatever is on the branch. Pipelines
that did not run for the change SHALL NOT appear.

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

### Requirement: The release map

The map SHALL draw each pipeline that ran for the change as one lane, the PR validation lane first, then the others by
name. Stages SHALL sit in vertical bands, before any environment, then Dev, Staging and Prod, so the same environment
lines up across pipelines. The bands SHALL be tinted one blue, lightest at Dev and deepest at Prod, so no band looks
turned off. Stages that ran side by side SHALL stack in one column. Stages that deploy to an environment SHALL be large,
other stages small; a large stage that has not run yet SHALL be outlined in its environment's blue, and a stage that
passed SHALL be a plain green circle at either size, with no ring. The selected stage SHALL be marked by its name, not
by a ring. Stages that have run SHALL be joined by a solid green line; stages still to run by a dashed grey line. The
PR validation lane SHALL end in "Merged", and the lanes after it SHALL start from that merge. The pipeline name, kind
and a link to the run SHALL head each lane. Pipeline words only: pipeline, run, stage, environment.

#### Scenario: Parallel stages

- **GIVEN** Development Deployment and the Security Scan started together
- **WHEN** the map shows the run
- **THEN** they are stacked in one column

#### Scenario: Not yet run

- **WHEN** a run waits before Production
- **THEN** the line into the Production stage is dashed

#### Scenario: A finished release

- **GIVEN** the change passed Staging and Prod
- **WHEN** the map shows
- **THEN** the Prod band is a deeper blue than the Staging band, not grey
- **AND** every passed stage is a plain green circle with no ring, the deploy stages larger than the others

#### Scenario: A selected stage

- **WHEN** the engineer selects Report Digital BOM
- **THEN** its name shows bold and underlined, and its circle gets no ring

#### Scenario: One lane per pipeline

- **GIVEN** the change ran through the PR pipeline and three CICD runs
- **WHEN** the map shows
- **THEN** it has two lanes, PR and CICD

## ADDED Requirements

### Requirement: A pull request not merged yet

While a watched pull request is active, the banner SHALL say where its checks are: "Running the PR checks" while its
validation runs, "Failed at Build" in red when a check failed, and "PR checks passed. Waiting for the pull request to
complete" in amber once they passed. When the pull request completes, the watch SHALL follow its merge commit with no
action from the engineer or the agent. When it is abandoned, the banner SHALL say so and the watch SHALL send no more
notices.

#### Scenario: Checks passed

- **GIVEN** pull request 112852 is active and its validation run passed
- **WHEN** the watch page shows
- **THEN** the amber banner reads "PR checks passed. Waiting for the pull request to complete"

#### Scenario: The pull request completes

- **GIVEN** pull request 112852 is watched while active
- **WHEN** it completes and CICD runs on its merge commit
- **THEN** the CICD lane joins the map under the PR lane and the banner follows the release

#### Scenario: Abandoned

- **WHEN** the watched pull request is abandoned
- **THEN** the banner reads "The pull request was abandoned" and the agent is told nothing more about it

### Requirement: The watch is the main page

ExoRelease SHALL open on the watch page of the repo: the selected watch's banner and map, and beside them a short list
of the repo's other watches, each with its title, pull request and status line. Picking a watch in the list SHALL show
only that one. With nothing watched, the page SHALL say so and let the engineer watch a pull request by its number.

#### Scenario: Two watches

- **GIVEN** pull requests 112630 and 112852 are watched
- **WHEN** the engineer picks 112852 in the list
- **THEN** the map shows only pull request 112852's runs

#### Scenario: Nothing watched

- **WHEN** the engineer opens ExoRelease for a repo with no watch
- **THEN** the page says nothing is watched and offers a box for a pull request number
