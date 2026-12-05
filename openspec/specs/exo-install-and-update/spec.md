# exo-install-and-update Specification

## Purpose
How the Exo tools are versioned, installed and kept current, so each Claude session pays for only what it uses and the
engineer can tell when a new build is out.

## Requirements

### Requirement: A version per change

Every build SHALL carry a version made of the major and minor version the repo states and the number of commits that
changed Exo since then, such as 0.1.42. Commits that change only docs or specs, or that change nothing in Exo once Exo
lives in a larger repo, SHALL NOT raise the version.

#### Scenario: A code change

- **GIVEN** Exo is at 0.1.41
- **WHEN** a commit changes ExoRelease and the tools are built
- **THEN** the packages are 0.1.42

#### Scenario: A docs change

- **GIVEN** Exo is at 0.1.42
- **WHEN** a commit changes only a spec
- **THEN** the next build is still 0.1.42

### Requirement: Started directly

The plugin SHALL start each Exo tool as an installed .NET tool, one process per tool, with no launcher process waiting
beside it.

#### Scenario: A new session

- **GIVEN** the three tools are installed
- **WHEN** a Claude session starts with the plugin on
- **THEN** it runs three Exo processes, one per tool

### Requirement: Update notice

A tool SHALL check once for a newer version of itself when its page first opens, in the background, from the package
source the engineer set, and SHALL NOT check when none is set. When one is newer, the page header SHALL say "Update available" with
that version and how to update. A tool whose page never opens SHALL NOT check.

#### Scenario: A newer build

- **GIVEN** ExoRelease 0.1.41 runs and 0.1.42 is in the package source
- **WHEN** the engineer opens its page
- **THEN** the header says "Update available: 0.1.42" and its tooltip says to ask the agent to update Exo

#### Scenario: An idle session

- **WHEN** a Claude session never opens an Exo page
- **THEN** its Exo tools make no update check

### Requirement: One update for all tools

An update script SHALL install or update all three tools to the newest version in the package source, or, when no
package source is given, in the newest release of the repo. When any of them is running, it SHALL name them and stop, unless asked to stop them first. It SHALL end by saying to run
`/reload-plugins` in every Claude session that uses Exo.

#### Scenario: Tools running

- **GIVEN** two Claude sessions run ExoRelease
- **WHEN** the engineer runs the update script without asking to stop running tools
- **THEN** it says ExoRelease is running in two processes and changes nothing

#### Scenario: Update

- **WHEN** the agent runs the update script and asks it to stop running tools
- **THEN** all three tools are at the newest version and the script says to run `/reload-plugins` in each session

#### Scenario: Install from the newest release

- **GIVEN** no package source is set and the engineer can read the repo
- **WHEN** the engineer runs the update script
- **THEN** all three tools are at the version of the newest release, and nothing it downloaded is left behind
