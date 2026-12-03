## ADDED Requirements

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
