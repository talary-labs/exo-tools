# Design

## Context

This is the first change in a new repo. It builds the read-only viewer: the .NET tool, its local web server, the git layer, and the React page. Later changes add comments, the MCP agent loop and Azure DevOps pull request threads on top of the same server and page, so the HTTP contract below is written to be extended, not replaced.

## Goals / Non-Goals

**Goals**

- `branchview open` shows any local branch's changes against the default branch in the browser.
- Folder tree, one file at a time, side-by-side or inline diff, whole-repo browsing, viewed ticks, live refresh.
- Runs on Windows and macOS with only `git` and the .NET 10 runtime installed.

**Non-Goals**

- Comments, the MCP server and Azure DevOps threads (later changes).
- Showing uncommitted work.
- Editing files.

## Decisions

### One .NET tool with a Vite-built page inside it

`src/BranchView` is an ASP.NET Core app packed as a .NET tool with command name `branchview`. `src/BranchView.Web` is a Vite React TypeScript app whose `npm run build` writes into `src/BranchView/wwwroot`. The tool serves those files with the static file middleware, with `WebRootPath` set under `AppContext.BaseDirectory` so it works when installed as a tool. Any path that is not under `/api` and is not a file falls back to `index.html`, so the page can own its routes.

The tool project builds the web app before its own build when `wwwroot/index.html` is missing (skip with `-p:SkipWebBuild=true`). `build.ps1` always builds the web app, then packs.

Alternative considered: Node for the server too. Rejected because the team builds and maintains its MCP servers in .NET.

### Command line

`branchview open [--repo <path>] [--branch <name>] [--base <name>] [--no-browser]`, parsed with System.CommandLine.

- `--repo` defaults to the current folder. The repo root comes from `git rev-parse --show-toplevel`.
- `--branch` defaults to the checked-out branch (`git symbolic-ref --short HEAD`). A detached HEAD without `--branch` is an error.
- The command opens the default browser (`UseShellExecute` on Windows, `open` on macOS, `xdg-open` elsewhere), prints the address to stdout, and runs until Ctrl+C.

`branchview` with no arguments is reserved for the MCP server in the next change. In this change it prints help.

### Web server

Kestrel listens on `127.0.0.1` port `0`; the bound port is read from the server addresses after start. A 32-byte random token is created per process.

Request checks, in order, for every request:

1. `Host` must be `127.0.0.1:<port>` or `localhost:<port>`, else 403.
2. If the query has `token=<token>`, set cookie `branchview_token` (HttpOnly, SameSite=Strict, Path=/) and redirect (302) to the same URL without `token`.
3. The cookie `branchview_token` or the header `X-BranchView-Token` must equal the token, else 401. Compare in constant time.

The review address is `http://127.0.0.1:<port>/reviews/<reviewId>?token=<token>`.

### Review identity and state

Review id = first 12 hex chars of SHA-1 over `<repo root>|<branch>` (repo root with forward slashes, lower-cased on Windows).

State is saved as JSON in `<git-dir>/branchview/<branch-slug>.json`, where `<git-dir>` comes from `git rev-parse --absolute-git-dir` and the slug replaces every character outside `[A-Za-z0-9._-]` with `-`. Writes go to a temp file then a rename, so a crash never leaves half a file. In this change the state holds only viewed ticks:

```json
{ "version": 1, "branch": "feature/x", "viewed": { "src/a.cs": "<head blob sha or 'deleted:<base blob sha>'>" } }
```

A file counts as viewed when its stored value equals its current head blob (or `deleted:<base blob>` for a deleted file). That is how a tick clears itself when the file changes: no event is needed.

### Git layer

All git calls go through one runner on CliWrap, with `GIT_TERMINAL_PROMPT=0`, `GCM_INTERACTIVE=never` and `-c core.quotepath=off`. Output is read as UTF-8.

| Step | Command |
| --- | --- |
| Default branch | `git symbolic-ref --short refs/remotes/origin/HEAD`; if unset, `git remote set-head origin --auto` then retry; then `main`, then `master` (local or `origin/`) |
| Refresh base | `git fetch --no-tags origin <base>` with a 20 second timeout; failure sets `baseStale` |
| Base ref | `origin/<base>` when it exists, else `<base>` |
| Merge base | `git merge-base <base ref> refs/heads/<branch>` |
| Changes | `git diff --raw -z -M --no-abbrev <merge base> <head>` for status and blob ids, plus `git diff --numstat -z -M <merge base> <head>` for binary detection |
| Blob sizes | `git cat-file --batch-check` |
| Content | `git cat-file blob <blob id>` (content by blob id avoids path quoting problems) |
| Whole tree | `git ls-tree -r -z --name-only <head>` |
| Uncommitted | only when `<branch>` is checked out in this working tree: `git status --porcelain=v1 -z`, counting entries |

A file is large when its blob is over 1 MB, or (found when content is read) over 5,000 lines. Large content is returned only when the request sets `force=true`. Binary content is never returned.

### Live refresh

A background loop checks each open review every 2 seconds with `git rev-parse refs/heads/<branch>`. When the head moves, the review is rebuilt and the server sends `review-updated` over Server-Sent Events. Polling was chosen over a file watcher because refs can live in `packed-refs` or in a shared git folder for worktrees, and polling one cheap command covers every case.

### HTTP contract

All JSON is camelCase. Paths use forward slashes.

`GET /api/reviews/{id}`

```json
{
  "id": "a1b2c3d4e5f6",
  "repoName": "app",
  "repoRoot": "C:/dev/app",
  "branch": "feature/x",
  "base": "main",
  "baseRef": "origin/main",
  "mergeBase": "9f3c2a1...",
  "head": "47be001...",
  "baseStale": false,
  "uncommittedCount": 0,
  "files": [
    {
      "path": "src/a.cs",
      "oldPath": null,
      "status": "modified",
      "binary": false,
      "large": false,
      "baseBlob": "e69de29...",
      "headBlob": "8ab686e...",
      "viewed": true
    }
  ]
}
```

`status` is one of `added`, `modified`, `deleted`, `renamed`. `files` is sorted by path, ordinal, case-insensitive.

`GET /api/reviews/{id}/tree` returns `{ "paths": ["README.md", "src/a.cs"] }`: every file in the branch tip.

`GET /api/reviews/{id}/content?path=<path>&side=base|head&force=false` returns
`{ "path": "src/a.cs", "side": "head", "binary": false, "large": false, "size": 1234, "content": "..." }`.
`content` is `null` when the file is binary, or large without `force=true`, or does not exist on that side. For a renamed file, `side=base` reads the old path. Unchanged files are read with `side=head`.

`PUT /api/reviews/{id}/viewed` with `{ "path": "src/a.cs", "viewed": true }` returns 204.

`GET /api/events?review=<id>` is a Server-Sent Events stream. Events: `review-updated` with data `{ "reviewId": "...", "head": "..." }`. A comment line is sent every 15 seconds to keep the connection open.

Unknown review id: 404. Path not in the review or tree: 404.

### Page

- Route `/reviews/:id`, selected file in the query string `?file=<path>`, kept in sync with `history.replaceState`.
- Folder tree built on the client from `files` (changed mode) or `tree.paths` plus `files` (whole-repo mode). A folder whose only child is one folder is joined into one row. Folders show `viewed/changed` counts. The filter matches the full path, ignoring case.
- Diffs with `@git-diff-view/react`, from the base and head content of the file. Side-by-side or inline, stored in `localStorage` under `branchview.diffLayout`.
- Unchanged files with Shiki, read-only.
- An `EventSource` on `/api/events`. On `review-updated` the page refetches the review and the open file.
- Colours from CSS variables with a light and a dark set (`prefers-color-scheme`).

## Risks / Trade-offs

- `@git-diff-view/react` might not cope with very long files. Mitigation: the large file rule (1 MB or 5,000 lines) keeps those behind a button.
- Fetching the base on open can be slow on big repos. Mitigation: 20 second timeout, then carry on with `baseStale`.
- Polling costs one git call per open review every 2 seconds. That is cheap at the expected one or two open reviews.
