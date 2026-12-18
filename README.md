# Exo

An agent engineering environment: local tools that run beside a Claude Code session. The chat is at the centre. Each
tool shows the work for one job, so you and the agent see the same thing, and either of you can start a thread on
anything in the view. A thread can go on in the page or in the chat; it stays one conversation.

| Tool | Job | Status |
| --- | --- | --- |
| ExoCode | Review a branch before it merges | Ported from BranchView onto the shared platform; behaviour unchanged |
| ExoRelease | Make sure a change is released, and the follow-ups are done | First version |
| ExoInvestigate | Investigate and report on an issue, with proof | First version |
| ExoMessageBus | Work with Service Bus queues, topics and dead letters | Designed, not built |

## The tools

The pictures show made-up data.

### ExoCode

![ExoCode shows the diff of a branch, with a note from the agent under two lines and a comment thread where the agent answers the developer](docs/images/exocode.png)

A branch's diff, with the agent's explanation under the lines it is about and a comment thread on one line.

### ExoRelease

![ExoRelease shows a change on a release map: the pull request checks passed, Dev and Staging are deployed, and Prod waits for approval, with the follow-ups below](docs/images/exorelease.png)

One change on its way to Prod: every pipeline that ran for it, a thread on the stage that waits, and the follow-ups.

### ExoInvestigate

![ExoInvestigate shows an investigation: the confirmed scope, a summary, a chart of a query result, and a finding that waits for the developer's decision](docs/images/exoinvestigate.png)

An investigation: the scope you confirmed, where it stands, a query kept as evidence, and a finding to confirm or reject.

## Start here

- What every tool promises: `openspec/specs/exo-design-ethos/spec.md`
- How every tool looks: `openspec/specs/exo-design-language/spec.md` and `docs/design/exo-design-language.md`
- How the conversation works: `openspec/specs/exo-conversation/spec.md`
- Decisions made, and what is still open: `docs/decisions.md`
- Working in the repo: `CLAUDE.md`

## Use

### Install the tools

You need:

- The .NET 10 SDK (`global.json`).
- The GitHub CLI (`gh`), logged in (`gh auth login`).

Then, from a clone of this repo, run:

```powershell
pwsh plugins/exo/skills/open/update-exo.ps1
```

With no `-Source`, it downloads the packages from the newest GitHub release and installs `exocode`, `exorelease` and
`exoinvestigate` as global .NET tools.

Run it again to update. Exo tools that run lock their files, so add `-StopRunning` to stop them first:

```powershell
pwsh plugins/exo/skills/open/update-exo.ps1 -StopRunning
```

Then run `/reload-plugins` in every Claude Code session that uses Exo, so it starts the new version.

### Add the Claude Code plugin

In Claude Code, add this repo as a marketplace and install the one plugin:

```
/plugin marketplace add talary-labs/exo-tools
/plugin install exo@exo
```

Claude Code adds the marketplace straight from GitHub, so no clone is needed for the plugin. From a clone you can
also give its folder instead: `/plugin marketplace add C:\dev\exo-tools`.

The plugin starts the installed tools directly. The commands are `/exo:code`, `/exo:release`, `/exo:investigate` and
`/exo:open`. Or just ask Claude to "review this branch", "track this change until it is released" or "investigate this
in ExoInvestigate".

### Releases

Every push to `main` runs the CI workflow (`.github/workflows/ci.yml`). When the build and tests pass, it makes a GitHub
release `v<version>` with the packages. Each build has its own version (`version.json`, counted from commits).

### Install a local build

To try work that is not released yet, build and install from `./artifacts`:

```powershell
./build.ps1
pwsh plugins/exo/skills/open/update-exo.ps1 -Source ./artifacts -StopRunning
```

To go back to the released tools, run the script without `-Source`. It removes each tool before it installs it, so
this works also when the local build has the higher version:

```powershell
pwsh plugins/exo/skills/open/update-exo.ps1 -StopRunning
```

Leave `EXO_PACKAGE_SOURCE` unset unless you always install local builds. When it names a folder or feed, the script
uses it in place of the GitHub release, old packages included, and a page says "Update available" when a newer build
is there. Unset, no page checks for updates.

To try a tool by hand: `dotnet run --project src/ExoRelease -- open --repo <a repo folder>`, or
`dotnet run --project src/ExoInvestigate -- open` for the investigations saved on this machine.

## Support

These are personal tools with no promise of support. [CONTRIBUTING.md](CONTRIBUTING.md) says what help fits, and
[SECURITY.md](SECURITY.md) says how to report a security problem in private.

## License

[MIT](LICENSE).
