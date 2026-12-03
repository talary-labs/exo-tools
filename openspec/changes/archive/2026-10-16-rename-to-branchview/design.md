# Design

## Names

| Old | New |
|---|---|
| `Contoso.Dealership.PreMerge` (projects, namespaces, package) | `BranchView` |
| command `premerge` | `branchview` |
| `PREMERGE_NO_BROWSER` | `BRANCHVIEW_NO_BROWSER` |
| cookie `premerge_token_<port>`, `premerge_prefs` | `branchview_token_<port>`, `branchview_prefs` |
| header `X-PreMerge-Token` | `X-BranchView-Token` |
| MCP server name `premerge` | `branchview` |
| skill `premerge-review` | `branchview-review` |
| thread source `premerge` | `branchview` |

MCP tool names (`open_review` and the rest) do not change.

## Saved reviews

Review files live in `<git-dir>/premerge/`. The first time BranchView needs the folder in a git folder, it moves `premerge` to `branchview` when only the old one exists. If both exist, the new one is used and the old one is left alone. A move that fails (another process moved it first, or a file is open) leaves the new folder in use.

Threads saved with the source `premerge` are read as `branchview`.

The page settings cookie is new under the new name, so the theme and diff layout fall back to their defaults once. The old `localStorage` key for the diff layout is still read as a fallback.

## Archived changes

Archived OpenSpec changes keep the old name. They record what was built at the time.
