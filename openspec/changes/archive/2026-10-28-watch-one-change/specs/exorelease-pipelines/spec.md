## MODIFIED Requirements

### Requirement: Open ExoRelease for a repo

ExoRelease SHALL open for any folder inside an Azure DevOps git repo, find the repo from its origin, and add it to the
session as a context named after the repo, with its local path and default branch. The repo's pipelines SHALL show on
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

### Requirement: Watch from the overview

A row SHALL offer Watch, which starts tracking that run's commit (as its pull request when the commit merged one), and
SHALL offer Open map instead when a watched change already runs through that pipeline. Both SHALL open the watch page.
PR validation rows SHALL NOT offer Watch.

#### Scenario: Watch a run

- **WHEN** the engineer presses Watch on the CI/CD row
- **THEN** ExoRelease watches that run's commit and opens its watch page
