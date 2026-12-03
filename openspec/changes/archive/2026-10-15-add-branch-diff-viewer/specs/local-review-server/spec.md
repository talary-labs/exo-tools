## ADDED Requirements

### Requirement: Open a review from the command line

The tool SHALL open a review of a local branch from the command line and show it in the developer's default browser.

#### Scenario: Current branch in the current folder

- **GIVEN** the developer is inside a git repo with `feature/x` checked out
- **WHEN** the developer runs `branchview open`
- **THEN** a review of `feature/x` opens in the default browser
- **AND** the command prints the review address

#### Scenario: Named repo, branch and base

- **WHEN** the developer runs `branchview open --repo C:\dev\app --branch feature/y --base develop`
- **THEN** a review of `feature/y` in that repo against `develop` opens

#### Scenario: No browser

- **WHEN** the developer runs `branchview open --no-browser`
- **THEN** the review address is printed and no browser opens

#### Scenario: Not a git repo

- **WHEN** the developer runs `branchview open` outside a git repo
- **THEN** the command stops with a message that the folder is not a git repo

#### Scenario: Unknown branch

- **WHEN** the developer runs `branchview open --branch does-not-exist`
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
- **THEN** it is saved inside the repo's git folder and never shows up as a change to commit

### Requirement: Only the local developer can open a review

The tool SHALL accept connections only from the same machine, and SHALL serve a review only to a browser that opened the review address with its secret token.

#### Scenario: Another machine on the network

- **WHEN** another machine tries to connect to the review server
- **THEN** the connection is refused because the server listens only on the local machine

#### Scenario: Request without the token

- **WHEN** a request reaches the server without the session token
- **THEN** the server rejects it and returns no review data

#### Scenario: Token is removed from the address

- **WHEN** the developer opens the review address that carries the token
- **THEN** the browser keeps the token in a cookie that page scripts cannot read
- **AND** the address bar no longer shows the token

#### Scenario: Request for a different host name

- **WHEN** a request reaches the server with a host name other than the local address
- **THEN** the server rejects it
