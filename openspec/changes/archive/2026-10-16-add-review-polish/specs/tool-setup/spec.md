# Spec Delta

## Purpose

Covers getting BranchView onto a developer's machine, connecting it to Claude Code, checking that the machine has what it needs, and running the same way on Windows and macOS.

## ADDED Requirements

### Requirement: Install and connect instructions

The repo SHALL have a README that explains how to build and install the tool from a local package, how to add it to Claude Code as an MCP server (installed, and run without installing), how to use it, and that publishing to an Azure Artifacts feed is planned.

#### Scenario: New developer installs

- **GIVEN** a developer with the .NET 10 SDK, git and Claude Code
- **WHEN** they follow the README's install and connect steps
- **THEN** `branchview` runs from any folder and Claude Code lists the BranchView tools

#### Scenario: Run without installing

- **WHEN** a developer follows the README's run-without-installing steps
- **THEN** Claude Code starts BranchView from the local package without a global install

### Requirement: Machine check

The `branchview doctor` command SHALL check for git, the Azure CLI, its `azure-devops` extension and an Azure CLI login, and SHALL print one line per check and a summary of which features work: reviews, the agent loop, and pull request comments.

#### Scenario: Everything present

- **GIVEN** git, the Azure CLI with its extension, and a logged-in Azure CLI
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
