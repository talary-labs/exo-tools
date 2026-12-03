# Design

## Context

After `add-branch-diff-viewer`, `add-agent-review-loop` and `add-azure-devops-pr-threads`, the tool has its full feature set. This change touches the page (shortcuts, performance), adds two commands (`branchview skill`, `branchview doctor`), a skill file and a README, and audits the code for macOS. It adds no HTTP route, SSE event or MCP tool.

See proposal.md for why. The requirements are in this change's four spec deltas.

## Goals / Non-Goals

**Goals**

- Every common review move has a key, and keys never steal typing.
- A 2,000 file branch and a 4,000 line diff feel the same as a small one.
- An agent that loads the skill, or only reads the server instructions, runs the loop without help.
- A developer on Windows or macOS gets from clone to a working Claude Code connection with the README alone, and `branchview doctor` explains what is missing.

**Non-Goals**

- Rebinding shortcuts.
- Publishing the package to a feed (the README only notes the plan).
- Linux support beyond what falls out of the macOS work.
- A CI pipeline.

## Decisions

### Keyboard shortcuts

One `keydown` listener on `window`, registered by a hook at the app root, with this table:

| Key | Action |
| --- | --- |
| `j` / `k` | next / previous file in the tree's visible order (respects mode, filter and collapsed folders: collapsed folders are skipped over but their files still count) |
| `n` / `p` | next / previous unresolved thread |
| `v` | toggle viewed on the open changed file |
| `c` | open the comment editor on the selected lines |
| `?` | toggle the help overlay |
| `Esc` | close the help overlay; in a comment editor, cancel it; otherwise clear the line selection |
| Ctrl+Enter, Cmd+Enter | in a comment editor, save |

Rules:

- Single-key shortcuts are ignored when `event.target` is an `input`, `textarea`, `select` or `contenteditable` element, when `event.isComposing` is true, and when Ctrl, Alt or Meta is held, so browser shortcuts keep working. `?` is matched on `event.key === "?"`, so the Shift it needs is allowed.
- Ctrl+Enter and Esc inside a comment editor are handled by the editor's own `onKeyDown`, which calls `stopPropagation`, so the window listener never sees them.
- `c` uses the current line selection from `add-agent-review-loop` (click or drag on line numbers). When there is none, it maps the browser text selection (`window.getSelection()`) inside the diff to line rows by walking up from the anchor and focus nodes to the row elements and reading their side and line number; a selection across both sides uses the side of the anchor. No selection shows a toast "Select lines first".
- `n` / `p` order: files in tree order; within a file, outdated threads first (they are listed above the diff), then by start line. Resolved threads and threads folded by Azure DevOps status are skipped. Overview-only threads are not in the order. The "current" thread is the last one navigated to, or, when the developer has scrolled since, the first thread at or below the top of the viewport. Moving to another file opens it, then scrolls once its diff has rendered.
- The help overlay is a modal dialog with focus trapped inside, listing the table above. On macOS it shows Cmd+Enter instead of Ctrl+Enter (`navigator.platform` or `navigator.userAgentData.platform` starting with `Mac`).

Alternative considered: a shortcut library such as `react-hotkeys-hook`. Rejected: seven keys and one input rule do not need a dependency.

### Performance

Page:

- The tree flattens to an array of visible rows (memoised on files, mode, filter and expanded set) and renders through `@tanstack/react-virtual` with a fixed row height, so the DOM holds only the rows on screen. The filter matches against a precomputed lower-case path array.
- File content is already fetched only for the open file. This change adds an LRU cache of the last 20 contents, keyed by `path|side|blob id` so a new commit misses the cache by itself, and a prefetch of the next file in tree order through `requestIdleCallback` (falling back to a 200 ms `setTimeout`).
- Diffs over 1,500 lines are built in a Web Worker with `@git-diff-view/file` (the same `DiffFile` the React component uses), rendered first with highlighting off, then re-rendered with the syntax result from the worker. Smaller diffs stay on the main thread as today.
- `j` / `k` and `n` / `p` never wait on a network call when the target is cached.

Server: no change is expected. If profiling the 2,000 file fixture shows the review endpoint above 500 ms, add `git cat-file --batch-check` batching where it is still per file. Task 2.4 measures it.

Alternative considered: paging the file list from the server. Rejected: the full list is needed for tree counts and the header, and 2,000 entries is a few hundred KB on localhost.

### The skill

- Lives at `skills/branchview-review/SKILL.md` in the repo, with frontmatter `name: branchview-review` and a `description` that triggers on asking for a BranchView review of the current branch.
- Body, in order: when to use it; the loop as numbered steps (`open_review`, tell the developer the address, `wait_for_feedback`, on `feedback` fix and commit then call `reply_to_comment` once per comment with the commit sha in the reply, then `refresh_review`, then wait again; on `pending` wait again; on `approved` stop and summarise); rules for questions (answer, do not resolve), outdated comments (read the file at the current head before acting), Azure DevOps threads (reply only through `reply_to_comment`, never post to the pull request, never use `az` to write), disagreement (reply with the reason, leave the thread open), and `resolved: true` only when the change fully addresses the comment; and "do not call `close_review` unless the developer asks".
- Embedded into the tool assembly as a resource (`<EmbeddedResource Include="..\..\skills\branchview-review\SKILL.md" LogicalName="branchview-review.SKILL.md" />`). `branchview skill` writes it to stdout as UTF-8 without a BOM, unchanged.
- The README tells the developer to save it with `branchview skill > ~/.claude/skills/branchview-review/SKILL.md` after creating the folder.
- The MCP server sets `ServerInstructions` to a five line summary of the same loop. A unit test checks that the summary names every tool that the skill's loop names.

`branchview skill --install [dir]` writes the same file to `dir/SKILL.md`, defaulting to `~/.claude/skills/branchview-review/`. It runs only when the developer types it; nothing installs the skill automatically.

### branchview doctor

Runs the checks in order and prints one line each to stdout (this command is not MCP mode):

| Check | How | Pass shows |
| --- | --- | --- |
| .NET runtime | `Environment.Version` | `[ok]   .NET 10.0.x` |
| git | `git --version`, warn below 2.30 | `[ok]   git 2.47.1` |
| Azure CLI | `az version --output json` through the az runner from `add-azure-devops-pr-threads`; reads `azure-cli` and `extensions.azure-devops` | `[ok]   Azure CLI 2.67.0 (UTF-8 runner)` |
| azure-devops extension | from the same output | `[ok]   azure-devops extension 1.0.1` |
| Azure CLI login | `az account show --output json`; pass if exit 0 (prints `user.name`), or if `AZURE_DEVOPS_EXT_PAT` is set | `[ok]   logged in as dev@example.com` |
| Repo (only inside a repo) | repo root, `origin` detection from `add-azure-devops-pr-threads` | `[ok]   repo on Azure DevOps: contoso / Contoso Engineering / Contoso.Cargo.Inspection` |
| Browser launcher | Windows: shell execute is always present; macOS: `/usr/bin/open` exists; Linux: `xdg-open` on `PATH` | `[ok]   browser launcher: open` |

Failed lines start with `[fail]`, warnings with `[warn]`, and say what to run (`Run az login.`, `Run az extension add --name azure-devops.`, `Install git from https://git-scm.com.`). Then a summary:

```
Reviews: work
Agent loop: works
Pull request comments: do not work (run az login)
```

Reviews and the agent loop need git; pull request comments need git, the Azure CLI, the extension and a login. Exit code 1 when git is missing, 0 otherwise. Each external call has a 15 second timeout; a timeout is a `[warn]`.

### macOS readiness

- Review identity: the repo root always comes from `git rev-parse --show-toplevel` (git returns a resolved path, so `/tmp` and `/private/tmp` give the same id), converted to forward slashes, and lower-cased only when `OperatingSystem.IsWindows()`.
- Paths inside the tool use `Path.Join` and never assume `\`; API paths stay forward slashes as before.
- Executables: `git` and `az` are found on `PATH`. On macOS, when not found, also try `/opt/homebrew/bin` and `/usr/local/bin`, because an MCP client started from the Dock may pass a short `PATH`. The `az.cmd` handling stays Windows-only.
- Browser: `open <url>` on macOS with output redirected (as set in `add-agent-review-loop`).
- The platform compatibility analyzer (CA1416) is on and warnings are errors, so a Windows-only API fails the build. Grep for `Registry`, `System.Management`, `\\` in string literals and `cmd.exe` as a review step.
- Platform-specific unit tests use xUnit v3 `Skip` with `SkipUnless` / `SkipWhen` on `OperatingSystem.IsWindows()` / `IsMacOS()` instead of `#if`.
- `build.ps1` runs under PowerShell 7 on macOS; the README also lists the plain commands it runs.

### README

Sections: what BranchView is (two sentences); requirements (.NET 10 SDK, git, optional Azure CLI with `azure-devops` extension); build and install (`./build.ps1`, then `dotnet tool install -g BranchView --add-source ./artifacts`, and `dotnet tool update` for later builds); connect to Claude Code (`claude mcp add branchview -- branchview`, with `--scope user` to use it in every repo; without installing: `claude mcp add branchview -- dnx BranchView --yes --add-source <absolute path to artifacts>`); install the skill; use it (ask Claude Code to review the branch in BranchView, or `branchview open` by hand); keyboard shortcuts table; Azure DevOps comments (`az login`, the extension, what is read and that nothing is written); troubleshooting (`branchview doctor`, `MCP_TOOL_TIMEOUT` when long waits are cut short, where the state file lives and that deleting it resets the review); later: installing from an Azure Artifacts feed once the package is published there, with the `--add-source` form to use then.

## Risks / Trade-offs

- [Single-key shortcuts clash with screen reader or browser extension keys] → they are off while typing and with modifiers; rebinding is a later change if anyone asks.
- [The diff worker path behaves differently from the main thread path] → both use the same `@git-diff-view/file` build, and a Vitest test compares their output on a fixture.
- [`dnx` prints to stdout on first download, which would corrupt the MCP stream] → `--yes` skips the prompt; task 5.3 checks that a first run through `dnx` lists the tools in Claude Code.
- [No macOS machine in CI] → unit tests skip by platform, and the verify group includes a run on a Mac.
