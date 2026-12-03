## MODIFIED Requirements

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
