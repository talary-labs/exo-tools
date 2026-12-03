# Tasks

## 1. ExoRelease server

- [x] 1.1 Find the pull request from the merge message, store it on new watches and use it for existing ones; verify
  with unit tests for both message forms and for the PR row joining the watch
- [x] 1.2 Short pipeline names on map rows and overview rows; verify with unit tests
- [x] 1.3 Add the banner's state; verify with unit tests for released, failed, waiting, running and nothing yet

## 2. ExoRelease page

- [x] 2.1 Bands tinted one blue deepening to Prod; covered amber with a dashed ring
- [x] 2.2 Banner with the large state icon and no environment badges; verify with a page test
- [x] 2.3 Key in a dialog with icons from a Key button; the line under the map gone; verify with a page test
- [x] 2.4 Rows after the PR row start from the merge
- [x] 2.5 Follow-up form without "Changes things"; verify with a page test
- [x] 2.6 Screenshot the real watch's copied state and check each item

## 3. Shared rules

- [x] 3.1 Tab hints, `untitledControls` and its test in `@exo/ui`
- [x] 3.2 Every page's main test checks for controls without a tooltip; add the missing tooltips in all three tools
- [x] 3.3 Theme follows into an open page on focus; verify with a test
- [x] 3.4 Update the design language doc and design notes

## 4. Checks

- [x] 4.1 Run `./build.ps1` and `openspec validate --specs`

## Workflow follow-up

- Archive with `openspec archive release-page-polish` and commit, leaving `plugins/exo/.mcp.json` out.
