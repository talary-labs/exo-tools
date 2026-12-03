# ExoCode

ExoCode is a local review tool for a branch before it merges, alone or with its pull request open. An AI agent such as Claude Code
opens a review over MCP, you read the branch's diff against the default branch in your browser, comment on
lines and send the comments to the agent, which fixes, commits and replies until you approve. Azure DevOps
pull request threads for the branch show alongside, read-only.

## Requirements

- .NET 10 SDK
- git 2.30 or later
- Node.js 20 or later, only to build from source (the page is a React app)
- Optional, for pull request comments: the Azure CLI, logged in

Windows and macOS are supported.

## Build

```powershell
./build.ps1
```

This runs the web tests and build, the .NET unit tests, and packs the tool into `./artifacts`. It needs
PowerShell 7 (`pwsh`) on macOS. The plain commands it runs:

```sh
cd src/ExoCode.Web && npm ci && npm test && npm run build && cd ../..
dotnet test --project test/ExoCode.UnitTests
dotnet pack src/ExoCode --configuration Release --output ./artifacts -p:SkipWebBuild=true
```

## Install

Build and install the Exo tools, then add the `exo` plugin: see [plugins/exo/README.md](../../plugins/exo/README.md).
Check the install with `exocode --version`. If `exocode` is not found, add the .NET tools folder to `PATH`
(`%USERPROFILE%\.dotnet\tools` on Windows, `~/.dotnet/tools` on macOS).

## Use

In Claude Code, inside the repo with your branch checked out: "review this branch in ExoCode". The agent
opens the review in your browser and waits. Comment on lines, send the batch, and the agent fixes, commits,
replies in each thread and waits again. Approve when you are done.

Without an agent:

```sh
exocode open                  # the checked-out branch against the default branch
exocode open --branch feature/x --base develop --no-browser
```

`exocode open` prints the review address and serves it until Ctrl+C.

Set `BRANCHVIEW_NO_BROWSER=1` to stop the agent's `open_review` from launching a browser; open the address it
returns by hand.

## Azure DevOps pull request comments

When `origin` is on Azure DevOps and the branch has an active pull request, its threads show in the review.
ExoCode signs in with your Azure CLI login and only reads them, from the Azure DevOps web API. Your replies and
the agent's replies stay in ExoCode; nothing is written to the pull request.

```sh
az login
```

A personal access token in `AZURE_DEVOPS_EXT_PAT` is used instead of the login when it is set.

## Troubleshooting

Run `exocode doctor` in the repo.
It checks the .NET runtime, git, the Azure CLI, the az login, the repo and its default branch, the browser launcher and the Claude Code
registration, prints a fix for each problem, and says which features work. It exits with 1 only when git is
missing.

- **No pull request comments**: `exocode doctor` names the missing piece (`az login`, or `origin` not on
  Azure DevOps).
- **Wrong default branch**: run `git remote set-head origin --auto`, or pass `--base`.
- **The agent's wait ends early**: Claude Code cuts long tool calls; raise `MCP_TOOL_TIMEOUT` (milliseconds)
  in the environment Claude Code starts in. The agent calls `wait_for_feedback` again on `pending` anyway.
- **Browser does not open**: open the printed address by hand. On Linux, install `xdg-utils`.
- **macOS, git or az not found when Claude Code starts from the Dock**: ExoCode also looks in
  `/opt/homebrew/bin` and `/usr/local/bin`. Otherwise start Claude Code from a terminal.
- **Reset a review**: delete `<git dir>/exocode/<branch>.json` (for example `.git/exocode/feature-x.json`).
  This removes its comments.
