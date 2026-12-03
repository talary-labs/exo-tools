# exorelease-follow-ups Specification

## Purpose
Act on what happens to a watched change without losing the plan: the tool, not the chat, holds what to do for each
outcome, tells the agent when the outcome happens, and keeps anything that changes things waiting for the engineer.

## Requirements

### Requirement: Follow-ups per outcome

A watch SHALL hold follow-ups for five outcomes: when the pull request merges, when any stage fails, when it is
released, when an approval waits, and when a stage is stuck. The agent SHALL propose follow-ups and say whether each
changes things; the engineer SHALL be able to add, edit, confirm and remove them on the page. A follow-up the engineer
adds SHALL count as confirmed, so the form to add one SHALL NOT ask whether it changes things.

#### Scenario: The agent proposes

- **WHEN** the agent proposes "Close task 1234 and raise the next pull request" for released, marked as changing things
- **THEN** the page lists it under "When it is released" as "Needs your confirm" with a green Confirm button

#### Scenario: Reading runs on its own

- **WHEN** the agent proposes "Read the failed log and find the cause" for failed, marked as not changing things
- **THEN** the page lists it as "Runs on its own"

#### Scenario: A follow-up for the merge

- **WHEN** the agent proposes "Close bug 1234" for merged, marked as changing things
- **THEN** the page lists it under "When the pull request merges" as "Needs your confirm"

#### Scenario: The engineer adds one

- **WHEN** the engineer adds a follow-up on the page
- **THEN** the form asks only for the outcome and what to do, and the follow-up counts as confirmed

#### Scenario: Unknown outcome

- **WHEN** the agent proposes a follow-up for an outcome that is not one of the five
- **THEN** it is refused, naming the five

### Requirement: Only the engineer confirms

Only the engineer SHALL confirm a follow-up that changes things, on the page. The agent SHALL be refused when it marks
such a follow-up done before the engineer confirmed it. The engineer SHALL be able to take a confirm back with Not now.

#### Scenario: Refused before confirm

- **GIVEN** "Raise the next pull request" is not confirmed
- **WHEN** the agent marks it done
- **THEN** it is refused and told to ask the engineer

#### Scenario: Done after confirm

- **GIVEN** the engineer confirmed it
- **WHEN** the agent marks it done with "Raised PR 4813"
- **THEN** the page shows it struck through with "Done: Raised PR 4813"

### Requirement: The agent is told when an outcome happens

When a watched change reaches an outcome, ExoRelease SHALL send the agent a notice, once per outcome and stage, through
its wait for feedback. The notice SHALL say what happened, the change, the run and its link, the stage and its key,
where the change is now, each follow-up for that outcome with whether it may run or needs the engineer's confirm, and
the folder to act in. A failure notice SHALL carry the end of the failed step's log, so the agent needs no second call.
A merge notice SHALL say that a change in a repo no pipeline deploys is done at merge. The agent SHALL NOT be told
again of an outcome it was already told. When the agent itself started the watch, it SHALL only be told of outcomes
after that.

#### Scenario: Failure notice

- **GIVEN** a watched change's run failed at Staging Service Tests
- **WHEN** ExoRelease next reads the pipelines
- **THEN** the agent's wait returns "Contoso.Crews.Boarding failed at Staging Service Tests" with the end of the log of the step "Run Service Tests"

#### Scenario: Merge notice

- **GIVEN** the agent watches an active pull request with a follow-up "Close bug 1234" for merged
- **WHEN** the pull request completes
- **THEN** the agent is told "Merged:" and the pull request's title, with that follow-up, even when no pipeline runs for the merge

#### Scenario: Released notice

- **GIVEN** a follow-up "Close task 1234" waits for the engineer's confirm
- **WHEN** the change is released
- **THEN** the agent is told "Released to Prod" and that this follow-up is NOT confirmed and must be asked about

#### Scenario: Told once

- **WHEN** ExoRelease reads the pipelines again and nothing changed
- **THEN** the agent receives nothing new

### Requirement: Classify a failure before any fix

On a failure the agent SHALL be told to classify it as our code, a flaky test, infrastructure, or an external check
before it tries a fix, and to never try a fix for an external check. The page SHALL show the class on the stage.

#### Scenario: External check

- **WHEN** the agent classifies a failure as an external check
- **THEN** the stage shows "External check" and the agent is reminded to tell the engineer the next step instead of fixing

### Requirement: Never approve, only read

ExoRelease SHALL only read Azure DevOps. A notice about a waiting approval SHALL say who can approve and that the agent
never approves a deployment.

#### Scenario: Waiting notice

- **WHEN** a watched change waits for approval to Prod
- **THEN** the agent's notice names who can approve and says approval stays with a person in Azure DevOps

### Requirement: Notices reach the session that opened the repo

A session's agent SHALL be told only about the repos it opened in that session. Notices that an earlier session left
untaken SHALL wait, and SHALL reach the agent of the first session that opens their repo. Comments the engineer sends
from the page SHALL still reach the agent of the session whose page they came from.

#### Scenario: Old news about another repo

- **GIVEN** yesterday's session watched repo B, and its released notices were never taken
- **WHEN** today's session opens only repo A and its agent waits
- **THEN** the agent receives nothing about repo B

#### Scenario: The repo is opened later

- **GIVEN** repo B has notices that no agent took
- **WHEN** a session opens repo B
- **THEN** its agent receives them
