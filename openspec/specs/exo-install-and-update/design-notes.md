# exo-install-and-update: design notes

- `version.json` (repo root): `"version": "0.1"`, `publicReleaseRefSpec` `^refs/heads/main$`, `pathFilters`
  `[".", ":!docs", ":!openspec"]`. Nerdbank.GitVersioning is a `GlobalPackageReference` in `Directory.Packages.props`.
  Other branches get a `-g<commit>` suffix. A build of uncommitted work has its commit's version.
- `plugins/exo/.mcp.json` starts `exocode`, `exorelease`, `exoinvestigate` with no arguments. `plugin.json` keeps the
  plugin's own version (marketplace); `PluginVersionShould` checks the tools' major and minor match `version.json`.
- `Exo.Platform.Hosting.ToolUpdates`: `Current` from the entry assembly's informational version (before `+`); the
  package id is `Talary.<entry assembly name>`. The first `GET /api/version` (mapped by
  `MapPageFallback`) starts one background check of `EXO_PACKAGE_SOURCE`, none when it is unset: a folder by its
  `.nupkg` names, a feed by `PackageBaseAddress/3.0.0` and `<id>/index.json` with the `az` token. Stable versions
  only; any error leaves the notice off.
- `@exo/ui` `useToolVersion` asks on load, after 20 seconds and every 30 minutes; `ToolHeader` shows `.update-chip`.
- `plugins/exo/skills/open/update-exo.ps1 [-Source] [-StopRunning] [-Force]`: exit 2 when tools run without
  `-StopRunning`; `dotnet tool update` or `install --global` with `--configfile` pointing at a temporary NuGet settings file that lists only the source (package source mapping refuses `--add-source`); `-Force` uninstalls first.
