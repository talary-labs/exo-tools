# Design

## Context

See proposal.md. The tool projects read their version from `plugins/exo/.claude-plugin/plugin.json` (0.1.0) and
`.mcp.json` starts `dotnet dnx Talary.<Tool>@0.1.0`. Measured: `dnx` 66 MB plus the tool about
50 MB, per tool.

## Decisions

### Versions: Nerdbank.GitVersioning

`version.json` at the repo root holds `"version": "0.1"`, `publicReleaseRefSpec` for `main`, and `pathFilters` that
count the whole folder except `docs` and `openspec`. In the team repo the file sits in Exo's folder, so its path filter
covers only Exo. It is a `GlobalPackageReference` in `Directory.Packages.props` (build only). The tool projects drop
their `<Version>`; `plugin.json` keeps the plugin's own version, and a test checks that the tools' major and minor
match `version.json`. Branches other than `main` get a `-g<commit>` suffix, which the update check ignores. MinVer was
the alternative; it needs tags.

### Started directly

`.mcp.json` runs `exocode`, `exorelease` and `exoinvestigate` (the tools' command names), installed with
`dotnet tool install -g`. The package is the same; only the start changes.

### The check

`Exo.Platform.Hosting.ToolUpdates` holds the running version (the entry assembly's informational version, without
build metadata) and starts the check on the first `GET /api/version`, which every page calls when it loads. The route
is mapped with the page fallback, which all three tools map. The source is `EXO_PACKAGE_SOURCE`, else the team feed. A
folder is read by its `.nupkg` file names; a feed by its v3 index's `PackageBaseAddress` and `<id>/index.json`, with
the Azure DevOps token from `az`. Only stable versions count. Errors leave the notice off.

### The notice

`ToolHeader` in `@exo/ui` asks `/api/version` on load and every 30 minutes, and shows an amber "Update available:
<version>" chip whose tooltip says to ask the agent to update Exo.

### The update script

`plugins/exo/skills/open/update-exo.ps1 [-Source <path or url>] [-StopRunning] [-Force]`: lists running `exocode`,
`exorelease` and `exoinvestigate` processes and stops unless `-StopRunning`; then for each tool `dotnet tool update -g`
(install when missing) from the source; `-Force` reinstalls the same version, for local builds of uncommitted work.
The `open` skill tells the agent to run it when the developer asks to update Exo.

## Risks / Trade-offs

- [Others must install the tools before the plugin works] → README and the open skill give the one command.
- [A local build of uncommitted work has the same version as its commit] → `-Force` reinstalls it.
