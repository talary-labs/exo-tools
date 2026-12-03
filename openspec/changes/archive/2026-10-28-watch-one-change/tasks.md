# Tasks

## 1. Server

- [x] 1.1 Watch an active or completed pull request, a commit resolving to its pull request, and no duplicates; verify
  with unit tests
- [x] 1.2 Follow an active pull request to its merge commit, or mark it abandoned, on refresh; verify with unit tests
- [x] 1.3 Banner for a pull request not merged yet and for an abandoned one; verify with unit tests
- [x] 1.4 `AlsoIn` on each lane; MCP results fold later runs and `open_release` returns the pipeline count; verify with
  unit tests

## 2. Page

- [x] 2.1 Change tab as default with the watch list and the pull request form; Repo pipelines tab without watch
  summaries; verify with page tests
- [x] 2.2 One lane per pipeline with the "Also in" line; verify with a page test

## 3. Skill and docs

- [x] 3.1 Update the release skill, the tool descriptions and the design notes

## 4. Checks and install

- [x] 4.1 Run `./build.ps1` and `openspec validate --specs`
- [x] 4.2 Install the new build locally and try it on Contoso.Cargo.Inspection with PR 112630 and PR 112852

## Workflow follow-up

- Archive with `openspec archive watch-one-change` and commit, leaving `plugins/exo/.mcp.json` out.
