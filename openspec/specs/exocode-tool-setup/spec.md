# exocode-tool-setup Specification

## Purpose
Gets ExoCode onto the developer's machine and into Claude Code from one plugin, keeps the plugin and the tool on one version, lets the developer check that the machine has what each feature needs, and works the same on Windows and macOS.

## Requirements

### Requirement: Install from the team plugin

Developers SHALL get ExoCode from the `exocode` plugin in the Exo plugin marketplace. The plugin SHALL bring the skill, and SHALL start the tool as an MCP server from the team's NuGet feed without a global install. The plugin README SHALL say what the machine needs and how to install and update the plugin. The tool README SHALL explain how to build the tool and run a local build.

#### Scenario: New developer installs

- **GIVEN** a developer with the .NET 10 SDK, git, Claude Code and access to the team's NuGet feed
- **WHEN** they install the plugin and start a new Claude Code session
- **THEN** Claude Code lists the ExoCode tools and the ExoCode skill

#### Scenario: Update while reviews are open

- **GIVEN** a Claude Code session has a review open
- **WHEN** the developer updates the plugin to a new version and starts a new session
- **THEN** the new session uses the new skill and the new version of the tool
- **AND** the open session keeps the version it started with, and its review goes on working

### Requirement: One version for the plugin and the package

The plugin, its marketplace entry, the package the plugin starts and the tool SHALL carry one version, set with one command. A pull request that changes ExoCode SHALL fail its build unless it raises that version. The main branch SHALL publish the package with that version, and any other branch SHALL publish a pre-release of it. A main build that changes ExoCode SHALL fail when its version is already published.

#### Scenario: Versions differ

- **GIVEN** the plugin version was changed by hand in only one file
- **WHEN** the unit tests run
- **THEN** a test fails and names the file that differs

#### Scenario: Change without a higher version

- **GIVEN** a pull request changes ExoCode and keeps or lowers the version of the target branch
- **WHEN** the pull request build runs
- **THEN** the build fails and says to run the set-version command

#### Scenario: Branch build

- **GIVEN** the version is 0.2.0
- **WHEN** the pipeline runs for a branch other than main
- **THEN** it publishes 0.2.0 with a pre-release suffix that holds the build id

#### Scenario: Main build

- **GIVEN** the version is 0.2.0
- **WHEN** the pipeline runs for main
- **THEN** it publishes 0.2.0

#### Scenario: Main build with a published version

- **GIVEN** 0.2.0 is already published
- **WHEN** the pipeline runs for a main commit that changes ExoCode and keeps 0.2.0
- **THEN** the build fails and says to raise the version

#### Scenario: Main build without an ExoCode change

- **GIVEN** 0.2.0 is already published
- **WHEN** the pipeline runs for a main commit that changes only the pipeline
- **THEN** the build passes and publishes nothing

### Requirement: Machine check

The `exocode doctor` command SHALL check for git, the Azure CLI and an Azure CLI login, and SHALL print one line per check and a summary of which features work: reviews, the agent loop, and pull request comments.

#### Scenario: Everything present

- **GIVEN** git and a logged-in Azure CLI
- **WHEN** the developer runs `exocode doctor`
- **THEN** every check shows as passed and the summary says reviews, the agent loop and pull request comments all work

#### Scenario: Not logged in to Azure

- **GIVEN** git and the Azure CLI are installed but the Azure CLI is not logged in
- **WHEN** the developer runs `exocode doctor`
- **THEN** the login check fails with "run az login"
- **AND** the summary says reviews and the agent loop work and pull request comments do not

#### Scenario: No git

- **GIVEN** git is not on the path
- **WHEN** the developer runs `exocode doctor`
- **THEN** the git check fails, the summary says nothing works without git, and the command exits with a non-zero code

#### Scenario: Set up twice

- **GIVEN** the plugin is turned on and the developer also added ExoCode as their own MCP server
- **WHEN** the developer runs `exocode doctor`
- **THEN** the Claude Code check warns that ExoCode starts twice and says how to remove their own registration

#### Scenario: Old skill copy

- **GIVEN** the plugin is turned on and an old copy of the skill is in the developer's own skill folder
- **WHEN** the developer runs `exocode doctor`
- **THEN** a check warns about the old copy and says which folder to delete

#### Scenario: Not set up

- **GIVEN** neither the plugin nor an MCP registration of ExoCode
- **WHEN** the developer runs `exocode doctor`
- **THEN** the Claude Code check warns and says how to install the plugin

#### Scenario: Run inside a repo

- **GIVEN** a repo whose `origin` is on Azure DevOps
- **WHEN** the developer runs `exocode doctor` inside it
- **THEN** the output also shows the organisation, project and repo found

### Requirement: Works on Windows and macOS

The tool SHALL behave the same on Windows and macOS: it SHALL accept native paths, show paths with forward slashes, find git and the Azure CLI on the path, and open the review in the default browser.

#### Scenario: macOS browser

- **GIVEN** a developer on macOS
- **WHEN** a review opens
- **THEN** the review opens in the default browser

#### Scenario: macOS repo path

- **GIVEN** a developer on macOS with a repo at `/Users/dev/src/app`
- **WHEN** the agent opens a review with that path
- **THEN** the review opens and the same review is found again on the next open

#### Scenario: Windows repo path with a different case

- **GIVEN** a developer on Windows
- **WHEN** a review is opened once with `C:\dev\App` and once with `c:\dev\app`
- **THEN** both open the same review
