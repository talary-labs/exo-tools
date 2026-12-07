# exo

Exo is a set of local tools that run beside a Claude Code session. The chat stays at the centre. Each tool shows the
work for one job in your browser, so you and Claude see the same thing, and either of you can start a thread on
anything the tool shows.

| Command | Tool | What it does |
| --- | --- | --- |
| `/exo:code` | ExoCode | Review a branch before it merges, alone or with its pull request open. Comment on lines; Claude fixes, replies and waits for the next batch. Claude also shows code it talks about in the review page. |
| `/exo:release` | ExoRelease | Track a change through every pipeline of its repo until it is released. Talk about any stage; anything that changes things waits for your confirm. |
| `/exo:investigate` | ExoInvestigate | Investigate an issue with Claude: every query kept as evidence, findings only you confirm, a timeline and a live report. Pairs with the investigation skill the developer uses. |
| `/exo:open` | | Which Exo tools are open in this session, and which need you. |

The tools' source, tests and specs are in this repo: [src](../../src) and [openspec/specs](../../openspec/specs).

## What you need

- .NET 10 SDK. The three tools are .NET tools, installed once (see Install); the plugin starts them directly.
- The GitHub CLI (`gh`), logged in with an account that can read `talary-labs/exo-tools`, to install from a release.
  Node.js too, only to build the tools yourself.
- git 2.30 or later.
- The Azure CLI, signed in with `az login`: ExoCode reads pull request threads with it, ExoRelease reads
  pipelines, ExoInvestigate runs KQL on Log Analytics, App Insights and ADX.

Windows and macOS are supported.

## Install

Install the tools once, from this repo:

```powershell
pwsh plugins/exo/skills/open/update-exo.ps1
```

It installs `exocode`, `exorelease` and `exoinvestigate` as global .NET tools from the newest GitHub release. To
install your own build instead, run `./build.ps1`, then the script with `-Source C:\dev\exo-tools\artifacts`. Run it
without `-Source` to go back to the newest release. Add `-StopRunning` when Exo tools are running, then run
`/reload-plugins` in each Claude Code session.

Set `EXO_PACKAGE_SOURCE` to that folder only if you always install local builds: the script then uses it in place of
the GitHub release, and the update check reads it too.

Then, in Claude Code, with this repo added as a marketplace:

```
/plugin install exo@exo
```

Start a new Claude Code session. Then ask Claude to "review this branch in ExoCode", "track this change until it
is released" or "investigate this in ExoInvestigate".

If you used BranchView before the plugin, remove your own setup, or a review tool starts twice:
`claude mcp remove --scope user branchview`, and delete `~/.claude/skills/branchview-review` if it exists.

## Update

Every build of Exo has its own version, `0.2.<commits that changed Exo>`. Run the script again to install the newest
release:

```powershell
pwsh plugins/exo/skills/open/update-exo.ps1 -StopRunning
```

With a package source set, a tool's page header says "Update available" when a newer build is in it. Pull, run
`./build.ps1`, and run the script with `-Source` as above, adding `-StopRunning`.

Windows locks a running tool, so `-StopRunning` stops the Exo tools of every Claude session first. Then run
`/reload-plugins` in each Claude session that uses Exo. Update the plugin's skills as usual (`/plugin marketplace
update exo`, then `/plugin update exo`).

## Troubleshooting

- **No Exo tools in Claude Code.** The tools are not installed, or not on the PATH. Run the install script above,
  then `/reload-plugins`.
- **Check the machine for ExoCode.** Run `exocode doctor` in a repo.

  It checks git, the Azure CLI and its login, the repo and the Claude Code setup, and prints a fix for each problem.
- **ExoInvestigate says "Run az login to read telemetry".** Sign in with `az login`, then ask Claude to run the query
  again.
