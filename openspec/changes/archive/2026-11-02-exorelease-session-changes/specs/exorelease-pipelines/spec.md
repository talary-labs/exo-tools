## MODIFIED Requirements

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
