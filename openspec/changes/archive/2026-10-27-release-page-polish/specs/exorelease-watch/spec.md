## MODIFIED Requirements

### Requirement: The runs that carry the change

A watch SHALL include the newest validation run of the change's pull request, and every run of the repo's pipelines
whose commit is the change or contains it. When the watch was started from a commit, the pull request SHALL be the one
the merge commit's message names. A pipeline's first such run is its row. Later runs that also carry the change SHALL
join the map as their own tinted rows, at most two per pipeline. Scheduled runs SHALL NOT join a watch, because they
pick up whatever is on the branch. Pipelines that did not run for the change SHALL NOT appear.

#### Scenario: A later run carries the change

- **GIVEN** the change's own run failed at Staging
- **WHEN** a later run for a newer commit that contains the change runs
- **THEN** it joins the map as a tinted row labelled "Later commit" with its short id, "includes yours"

#### Scenario: A run that does not carry the change

- **WHEN** a run is for a commit that does not contain the change
- **THEN** it is not on the map

#### Scenario: Nothing yet

- **WHEN** no pipeline has picked up the change
- **THEN** the map says so and fills in as runs start

#### Scenario: Watched from the merge commit

- **GIVEN** the engineer watched commit 4e9e582, "Merge pull request 111456 from campaign/246676-pr-spn into main"
- **WHEN** the map shows
- **THEN** its first row is the PR validation run for pull request 111456, ending in "Merged"
- **AND** the banner names PR 111456

#### Scenario: Pipelines that did not run

- **GIVEN** the repo's App Settings pipeline did not run for the change
- **WHEN** the map shows
- **THEN** that pipeline is not on the map and not named under it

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

The map SHALL draw each pipeline of the watch as one row, the PR validation row first, then the others by name. Stages
SHALL sit in vertical bands, before any environment, then Dev, Staging and Prod, so the same environment lines up
across pipelines. The bands SHALL be tinted one blue, lightest at Dev and deepest at Prod, so no band looks turned off.
Stages that ran side by side SHALL stack in one column. Stages that deploy to an environment SHALL be large, other
stages small; a large stage that has not run yet SHALL be outlined in its environment's blue, and a stage that passed
SHALL be a plain green circle at either size, with no ring. The selected stage SHALL be marked by its name, not by a
ring. Stages that have run SHALL be joined by a solid green line; stages
still to run by a dashed grey line. The PR validation row SHALL end in "Merged", and the rows after it SHALL start from
that merge. The pipeline name, kind and a link to the run SHALL head each row. Pipeline words only: pipeline, run,
stage, environment.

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

## ADDED Requirements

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
