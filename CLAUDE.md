# CLAUDE.md

Exo is a suite of local tools that run beside a Claude Code session. The chat stays at the centre; each tool shows the
work for one job so the engineer and the agent see the same thing, and either can start a thread on anything shown.
Read `openspec/specs/exo-design-ethos` before designing anything new.

## Layout

```
Exo.slnx
src/Exo.Platform/           .NET library every tool shares: MCP host, local web server and its security, live page
                            events, conversation (threads, drafts, batches, notices, core MCP tools), saved state,
                            git runner, read-only Azure DevOps client
src/ExoCode/ + .Web/        ExoCode (was ExoBranch, before that BranchView): review a branch, show and explain code
src/ExoRelease/ + .Web/     ExoRelease: track a change through every pipeline until it is released
src/ExoInvestigate/ + .Web/ ExoInvestigate (was ExoInsights): investigate an issue with read-only KQL, evidence,
                            findings and a live report
packages/exo-ui/            @exo/ui: shared page parts (themes, icons, layout, live updates, threads, thread button,
                            Conversation tab, Session tab) and exo.css
test/*.UnitTests/           xUnit v3, Shouldly, NSubstitute; one project per .NET project
plugins/exo/                The one Claude Code plugin: skills code, release, investigate, open (/exo:<skill>), the MCP
                            config of every tool, and plugin.json, which holds the version of every tool
openspec/                   specs (behaviour only) with design-notes.md beside them; archived BranchView changes
docs/                       hand-off, BranchView export, design language, decisions
```

## Commands

```powershell
npm ci                                       # one npm workspace for packages/exo-ui and every *.Web
npm test                                     # every web package's tests
dotnet build Exo.slnx                        # builds a page first when its wwwroot is missing
dotnet test --project test/Exo.Platform.UnitTests
dotnet test --project test/ExoCode.UnitTests
dotnet test --project test/ExoRelease.UnitTests
dotnet test --project test/ExoInvestigate.UnitTests
./build.ps1                                  # web tests and builds, unit tests, pack every tool into ./artifacts
pwsh plugins/exo/skills/open/update-exo.ps1 -Source ./artifacts -StopRunning   # install the build as global tools
pwsh plugins/exo/skills/open/update-exo.ps1                                     # install the newest GitHub release
openspec validate --specs
```

## How work is delivered

- Work on a feature branch named `change/<name>`, then squash merge it into `main`. Pull requests are allowed, not
  required.
- The CI workflow (`.github/workflows/ci.yml`) runs `build.ps1` on every push to `main` and every pull request. On
  `main` it also makes a GitHub release `v<version>` with the packages.

## Architecture rules

- One tool, one process, one MCP server on stdio, one page on 127.0.0.1 on a random port. Nothing writes to stdout but
  the MCP protocol; logs go to stderr.
- Shared server parts live in `Exo.Platform`, shared page parts in `@exo/ui`. A tool adds only its domain.
- MCP tools in two layers: `CoreTools` from the platform (`wait_for_feedback`, `reply_in_thread`, `set_item_status`,
  `get_selection`, `close_session`) plus the tool's own, both with `WithTools<T>()`. ExoCode keeps its historic names.
  Give every optional tool parameter a default (`= null`), or the agent is made to pass it.
- Every message to the agent starts with `ExoContextInfo.Header(...)`: context kind and name, local path, facts, anchor.
- Every thread belongs to one context; replies go by thread id and are refused across contexts.
- Tools only read external systems. Azure DevOps through `Exo.Platform.AzureDevOps` (GET only, `az account
  get-access-token` or `AZURE_DEVOPS_EXT_PAT`); other Azure services with tokens from `Exo.Platform.Azure.AzCliTokens`.
  ExoInvestigate refuses KQL management commands. Anything that changes things waits for the engineer's confirm on the
  page.
- Saved state lives on the engineer's machine, never in a repo: ExoCode in the repo's git folder, ExoRelease and
  ExoInvestigate in `%LOCALAPPDATA%\Exo\<tool>\sessions\<Claude session id>` (`EXO_STATE_DIR` overrides the
  `Exo` folder; the id comes from `CLAUDE_CODE_SESSION_ID`). Each Claude session has its own work; earlier sessions'
  work is moved in, never shared. Saves are atomic; one process claims a session's state.
- Security: page shell paths open without the token; every `/api` route needs it (header `X-Exo-Token` or the
  `<tool>_token_<port>` cookie); the `Host` header must be the machine itself.
- Look and words: `docs/design/exo-design-language.md`. Use the tokens in `exo.css`, never raw colours.
- Versions come from commits (`version.json`, Nerdbank.GitVersioning); never set `<Version>` in a project. The plugin
  starts the installed tools (`exocode`, `exorelease`, `exoinvestigate`); `update-exo.ps1` installs them.
- Every Claude session starts every tool, so a tool does nothing on its own (no polling, no update check, no network)
  until the session uses it.

## Conventions

- C#: .NET 10, nullable, warnings as errors, primary constructors, collection expressions, file-scoped namespaces.
  Central Package Management; packages from nuget.org only.
- Tests: class `{Sut}Should`, methods read as sentences, Arrange/Act/Assert. Git tests use throwaway repos. Azure DevOps
  tests use recorded answers in `Fixtures/`, emails and names removed. Run only `*UnitTests` projects.
- Web: React 18, TypeScript strict, Vitest; `@exo/ui` is consumed as source through the npm workspace.
- Invoke the `comment-writing` skill before writing comments.
- OpenSpec: follow `.claude/skills/openspec-authoring-guidance`. Specs describe behaviour the engineer or agent sees;
  technical facts go in the `design-notes.md` beside the spec.
- Never write to, push to or comment on a repo, pipeline or pull request used as test data.
