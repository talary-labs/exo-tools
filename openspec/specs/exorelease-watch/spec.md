# exorelease-watch Specification

## Purpose
Track one change, not one pipeline, until it is released: its pull request's checks, then every run that carries its
merge commit across the repo's pipelines, drawn as one release map under a banner that says where the change is now.

## Requirements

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

### Requirement: Stage states

Every stage SHALL show one state:

| State | Means | Look |
| --- | --- | --- |
| Passed | Finished with success | Filled green, white tick |
| Failed | Finished with an error | Solid red, white cross |
| Covered | Failed, but a later run with the change passed the same stage | Amber cross, amber dashed ring, amber pill naming the covering run |
| Running | Running | White, ring, spinner |
| Waiting | Needs a person to approve | White, pause mark, dashed halo, pill with the time waited |
| Stuck | Running much longer than this stage usually takes | White, pause mark, dashed halo, pill with the time run |
| Not started | Not started yet | White, light ring |
| Not run | The run ended without it | White, light ring |

#### Scenario: Waiting for approval

- **GIVEN** the Production deployment's approval check is open
- **WHEN** the map shows the stage
- **THEN** it shows Waiting with a pill such as "Waiting · 42 min", and the details list who can approve

#### Scenario: Skipped after a failure

- **GIVEN** a run failed at Staging Service Tests
- **WHEN** the map shows its Production stages
- **THEN** they show Not run

#### Scenario: Stuck

- **GIVEN** a stage usually takes 10 minutes
- **WHEN** it has run for 31 minutes
- **THEN** it shows Stuck

### Requirement: Covered failures are not chased

A failed stage SHALL be covered when a later run of the same pipeline, whose commit contains the change, passed the same
stage. Covered SHALL show amber with a dashed ring, not red, and SHALL NOT count as needing the engineer. The engineer
SHALL be able to reopen a covered failure; it then shows as failed again and the agent is told.

#### Scenario: Covered by a later run

- **GIVEN** run 1.0.1814 failed at Staging Service Tests for the change
- **WHEN** run 1.0.1819, for a later commit that contains the change, passed Staging Service Tests
- **THEN** the failure shows Covered, amber with a dashed ring, with the pill "Covered by run 1.0.1819"

#### Scenario: Reopen

- **WHEN** the engineer presses "Not covered, reopen" on a covered stage
- **THEN** the stage shows Failed and the agent receives a failure notice for it

### Requirement: Released

A change SHALL count as released when a run that carries it passed a stage that deploys to Prod. A pipeline with no Prod
stage SHALL count as passed when all its stages passed.

#### Scenario: Released through a later run

- **GIVEN** the change's own run failed and a later run that contains it reached Prod
- **WHEN** the banner shows
- **THEN** it reads "Released to Prod" with "Via a later run, 1.0.1819 for commit d194a87, which contains your change"

### Requirement: The status banner

The watch view SHALL open with one banner in plain words, coloured by level, with a large icon that matches the key's
icon for the state, showing the change (its title, pull request and short commit id), how long the current state has
lasted, and the one action that moves it on. It SHALL NOT show environment badges. The banner SHALL say, first that
applies: a failure in a pipeline that deploys to Prod ("Failed at Staging (Staging Deployment)", red, action Show
failed log); released ("Released to Prod", green, action Confirm follow-ups while some wait for confirm); waiting for
approval ("Waiting for approval to deploy to Prod", amber, action Open approval in Azure DevOps); stuck (red); running
("Deploying to Staging", blue); passed. Any other failure or stuck stage SHALL show as a red strip under the banner,
with Show failed log.

#### Scenario: Infra failed while the app waits

- **GIVEN** the app pipeline waits for Prod approval and the infra pipeline failed at Dev
- **WHEN** the watch view opens
- **THEN** the banner is amber "Waiting for approval to deploy to Prod" and a red strip says the infra pipeline failed at Dev and needs you

#### Scenario: Released

- **GIVEN** the change passed its Prod deployment
- **WHEN** the watch view opens
- **THEN** the green banner reads "Released to Prod" with the key's large passed icon, and shows no environment badges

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

### Requirement: Talk about any stage

Selecting a stage SHALL show its details under its row (state, how long it waited or took, how long it usually takes,
who can approve, what covered it, the failure type the agent gave) with Show log and Open in Azure DevOps, and SHALL
tell the agent that this is what the engineer points at. Each stage SHALL carry the thread button; its threads show
under its row, labelled with the stage.

#### Scenario: Select a failed stage

- **WHEN** the engineer selects a failed stage and asks the agent "why?"
- **THEN** the agent can read that the selection is that stage, with the repo and local path, and read its log

#### Scenario: Show the log

- **WHEN** the engineer presses Show failed log
- **THEN** a dialog shows the end of the failed step's log, without the time stamps

### Requirement: Stop watching

The engineer and the agent SHALL be able to stop a watch. A stopped watch SHALL send no more notices.

#### Scenario: Stop

- **WHEN** the engineer presses Stop watching
- **THEN** the page says the change is no longer watched and the agent receives nothing more about it

### Requirement: The map key

The map SHALL offer its key in a help dialog, opened from a Key button beside the map's heading and closed with Escape.
The key SHALL list every stage state, an environment stage in each environment, and the dashed line, each with the
icon the map uses.

#### Scenario: Open the key

- **WHEN** the engineer presses Key
- **THEN** a dialog lists Passed, Failed, Failed covered by a later run, Running, Waiting or stuck, Not started, the Dev,
  Staging and Prod stages and Not run yet, each beside its icon

#### Scenario: The map has no key line

- **WHEN** the map shows
- **THEN** no key and no sentence about large stages sits under it

### Requirement: A pull request not merged yet

While a watched pull request is active, the banner SHALL say where its checks are: "Running the PR checks" while its
validation runs, "Failed at Build" in red when a check failed, and "PR checks passed. Waiting for the pull request to
complete" in amber once they passed. When the pull request completes, the watch SHALL follow its merge commit with no
action from the engineer or the agent. When it is abandoned, the banner SHALL say so and the watch SHALL send no more
notices. While it is active, the watch SHALL take the pull request's current name, so a rename shows
within one refresh.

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

#### Scenario: The pull request is renamed

- **GIVEN** pull request 114702 is watched while active, named "Story 253114: Create the ADX alert rules under new names"
- **WHEN** the engineer renames it in Azure DevOps
- **THEN** after the next refresh the banner, the drop-down and the Session tab show the new name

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

### Requirement: Links to the pull request

Where ExoRelease names a watched pull request, the name SHALL link to the pull request in Azure DevOps and open it in a
new browser tab. This SHALL hold on the status banner, on the Session tab and in the watches from earlier sessions.

#### Scenario: Open the pull request from the banner

- **GIVEN** a watch of PR 112852
- **WHEN** the engineer clicks "PR 112852" on the status banner
- **THEN** the pull request opens in Azure DevOps in a new tab

#### Scenario: A watch from an earlier session

- **GIVEN** an earlier session left a watch of PR 112281 open
- **WHEN** the engineer opens the repo's Change tab
- **THEN** "PR 112281" in the watches from earlier sessions links to the pull request in Azure DevOps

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
