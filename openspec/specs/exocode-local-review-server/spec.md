# exocode-local-review-server Specification

## Purpose
Serves the review page on the developer's own machine, from the command line or from an agent session, so only the developer can open it, several sessions can run side by side, and a review comes back as it was left when the branch is opened again.

## Requirements

### Requirement: Open a review from the command line

The tool SHALL open a review of a local branch from the command line and show it in the developer's default browser.

#### Scenario: Current branch in the current folder

- **GIVEN** the developer is inside a git repo with `feature/x` checked out
- **WHEN** the developer runs `exocode open`
- **THEN** a review of `feature/x` opens in the default browser
- **AND** the command prints the review address

#### Scenario: Named repo, branch and base

- **WHEN** the developer runs `exocode open --repo C:\dev\app --branch feature/y --base develop`
- **THEN** a review of `feature/y` in that repo against `develop` opens

#### Scenario: No browser

- **WHEN** the developer runs `exocode open --no-browser`
- **THEN** the review address is printed and no browser opens

#### Scenario: Not a git repo

- **WHEN** the developer runs `exocode open` outside a git repo
- **THEN** the command stops with a message that the folder is not a git repo

#### Scenario: Unknown branch

- **WHEN** the developer runs `exocode open --branch does-not-exist`
- **THEN** the command stops with a message that the branch does not exist

#### Scenario: Server keeps running

- **WHEN** a review is open
- **THEN** the command keeps serving the page until the developer stops it

### Requirement: The same review is found again

The tool SHALL give a review the same identity each time the same branch of the same repo is opened, so ticks and other review state come back.

#### Scenario: Reopening a review

- **GIVEN** the developer ticked files in a review of `feature/x` and stopped the tool
- **WHEN** the developer opens a review of `feature/x` in the same repo again
- **THEN** the same files are still ticked

#### Scenario: Review state stays out of the repo history

- **WHEN** review state is saved
- **THEN** it stays with the repo on this machine and never shows up as a change to commit

### Requirement: Only the local developer can open a review

The tool SHALL accept connections only from the same machine, and SHALL serve a review only to a browser that opened the review address, which carries a secret for that server.

#### Scenario: Another machine on the network

- **WHEN** another machine tries to connect to the review server
- **THEN** the connection is refused

#### Scenario: Request without the secret

- **WHEN** a request reaches the server without the server's secret
- **THEN** the server refuses it and returns no review data

#### Scenario: Secret is removed from the address

- **WHEN** the developer opens the review address that carries the secret
- **THEN** the browser remembers the secret for this server, where scripts on the page cannot read it
- **AND** the address bar no longer shows the secret

#### Scenario: Request for a different host name

- **WHEN** a request reaches the server addressed to a host name other than this machine's local address
- **THEN** the server refuses it

### Requirement: Several servers in one browser

The tool SHALL let one browser use review pages from several running servers at the same time, for example one per Claude Code session. Opening one server's review address SHALL NOT stop the browser reaching another server.

#### Scenario: Two sessions open reviews

- **GIVEN** two Claude Code sessions each run their own server and the browser shows a review page from each
- **WHEN** the developer opens the second review's address after the first
- **THEN** both pages keep loading review data, comments and live updates

### Requirement: One session saves a branch's review

The system SHALL let only the session that holds a branch save that branch's review. A session whose review was taken over SHALL stop saving it at once, and SHALL NOT change the saved review afterwards.

#### Scenario: Old session after a take-over

- **GIVEN** a second session took over the review of `feature/x`
- **WHEN** the developer adds a comment on the first session's page
- **THEN** the comment is refused and the saved review is unchanged

#### Scenario: Closing the tab

- **GIVEN** a session has a review of `feature/x` open
- **WHEN** the developer closes the review's browser tab
- **THEN** the session still holds `feature/x`

### Requirement: A reopened review shows what is saved

When a session opens a review that it closed before, the review SHALL show the saved state, including every change other sessions made while it was closed.

#### Scenario: Changes from another session

- **GIVEN** session A closed the review of a branch
- **AND** session B then opened the review, replied to an explanation step, dismissed the explanation and closed the review
- **WHEN** session A opens the review again
- **THEN** the explanation does not show
- **AND** the reply from session B shows in its thread
