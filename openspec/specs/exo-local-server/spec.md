# exo-local-server Specification

## Purpose
Every Exo tool runs on the engineer's own machine, as one process that the agent starts, with a page only that
engineer's browser can use. These guarantees are the same in every tool.

## Requirements

### Requirement: One process per tool, started by the agent

Each tool SHALL run as one process that serves the agent's tools and the page. The page SHALL start on first use, on a
port of its own, and SHALL live as long as the process.

#### Scenario: First use

- **WHEN** the agent first opens a tool in a session
- **THEN** the tool starts its page and returns the page address

#### Scenario: Agent connection stays clean

- **WHEN** the tool writes logs
- **THEN** they never mix into its connection with the agent

### Requirement: Only this engineer's browser can use the page

The page SHALL answer only on the machine itself, and only to a browser that came through the address the tool gave,
which carries a secret for this run. Other addresses that point at the machine SHALL be refused. The page frame itself
holds no data and SHALL open without the secret, so a link can open it.

#### Scenario: Without the secret

- **WHEN** a request for data comes without the run's secret
- **THEN** it is refused

#### Scenario: Another site's address

- **WHEN** a request names another host than the machine itself
- **THEN** it is refused

#### Scenario: A change from another page on the machine

- **GIVEN** the engineer's browser holds the tool's sign-in
- **WHEN** a page served from another port on the machine asks the tool to change something, such as sending drafts
- **THEN** the request is refused, because only the tool's own page may make changes with the browser's sign-in

#### Scenario: Two tools, two secrets

- **GIVEN** ExoCode and ExoRelease are open in one browser
- **WHEN** both pages run
- **THEN** each keeps its own secret and neither can read the other's data

### Requirement: Live updates

An open page SHALL learn of every change from the tool within seconds, without a reload, and SHALL say when the tool
stops answering and recover when it is back.

#### Scenario: Tool stops

- **WHEN** the tool's process ends while the page is open
- **THEN** the page says the tool stopped answering
- **AND** when the tool is back, the page reconnects and reads everything again

### Requirement: Saved state is safe

A tool SHALL save its state so a crash leaves either the old state or the new one, never half of it. A saved file that
cannot be read SHALL be set aside and the tool SHALL start empty. A file saved by a newer version SHALL be left alone and
the tool SHALL ask for an update.

#### Scenario: Unreadable state

- **WHEN** the saved state is damaged
- **THEN** the tool keeps a copy of it beside the new one and starts empty

### Requirement: Azure DevOps through the engineer's own sign-in, read only

A tool that reads Azure DevOps SHALL use the engineer's Azure CLI sign-in, or a personal access token when one is set,
and SHALL only read. When it cannot read, it SHALL say why and how to fix it: install the Azure CLI, add its DevOps
extension, or sign in.

#### Scenario: Not signed in

- **WHEN** the engineer has not signed in to the Azure CLI
- **THEN** the tool says "Run az login to read from Azure DevOps."
