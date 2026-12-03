# Tasks

## 1. Versions

- [x] 1.1 Add Nerdbank.GitVersioning and `version.json` with path filters; drop the fixed versions; verify the packs
  carry `0.1.<count>` and the plugin version test passes

## 2. Install and check

- [x] 2.1 `.mcp.json` starts the installed tools; update the plugin version test
- [x] 2.2 `ToolUpdates` and `GET /api/version`; verify with unit tests for a folder source, version order and the route
- [x] 2.3 The header's update notice in `@exo/ui`; verify with a test
- [x] 2.4 The update script and the open skill's instructions; README

## 3. Checks and install

- [x] 3.1 Run `./build.ps1` and `openspec validate --specs`
- [x] 3.2 Install the tools with the script, set `EXO_PACKAGE_SOURCE` to the local artifacts, and check one process per
  tool

## Workflow follow-up

- Archive with `openspec archive exo-tool-updates` and commit.
