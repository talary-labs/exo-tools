## MODIFIED Requirements

### Requirement: Machine check

The `branchview doctor` command SHALL check for git, the Azure CLI and an Azure CLI login, and SHALL print one line per check and a summary of which features work: reviews, the agent loop, and pull request comments.

#### Scenario: Everything present

- **GIVEN** git and a logged-in Azure CLI
- **WHEN** the developer runs `branchview doctor`
- **THEN** every check shows as passed and the summary says reviews, the agent loop and pull request comments all work

#### Scenario: Not logged in to Azure

- **GIVEN** git and the Azure CLI are installed but the Azure CLI is not logged in
- **WHEN** the developer runs `branchview doctor`
- **THEN** the login check fails with "run az login"
- **AND** the summary says reviews and the agent loop work and pull request comments do not

#### Scenario: No git

- **GIVEN** git is not on the path
- **WHEN** the developer runs `branchview doctor`
- **THEN** the git check fails, the summary says nothing works without git, and the command exits with a non-zero code

#### Scenario: Run inside a repo

- **GIVEN** a repo whose `origin` is on Azure DevOps
- **WHEN** the developer runs `branchview doctor` inside it
- **THEN** the output also shows the organisation, project and repo found
