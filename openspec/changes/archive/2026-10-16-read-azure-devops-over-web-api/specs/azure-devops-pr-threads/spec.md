## MODIFIED Requirements

### Requirement: Works without Azure DevOps

The review SHALL work without pull request threads when the repo is not on Azure DevOps, the `az` tool is missing, the developer is not logged in, or Azure DevOps cannot be reached. The page SHALL show a small notice saying which, except for repos not on Azure DevOps. The system SHALL sign in through the developer's Azure CLI login and SHALL NOT need the Azure CLI's `azure-devops` extension.

#### Scenario: Repo not on Azure DevOps

- **GIVEN** a repo whose `origin` is on GitHub
- **WHEN** the review opens
- **THEN** the review works and no pull request notice is shown

#### Scenario: az not installed

- **GIVEN** a repo on Azure DevOps and no `az` tool on the machine
- **WHEN** the review opens
- **THEN** the review works and the page shows a notice that the Azure CLI is needed for pull request comments

#### Scenario: Not logged in

- **GIVEN** a repo on Azure DevOps and an `az` tool that is not logged in
- **WHEN** the review opens
- **THEN** the review works and the page shows a notice to run `az login`

#### Scenario: Azure DevOps fails after threads were shown

- **GIVEN** threads were fetched earlier
- **WHEN** a later fetch fails
- **THEN** the earlier threads stay on the page and the notice says the last fetch failed

#### Scenario: No azure-devops extension

- **GIVEN** a logged-in Azure CLI without the `azure-devops` extension
- **WHEN** the review opens on a branch with a pull request
- **THEN** the pull request comments are shown
