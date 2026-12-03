# exocode-branch-diff design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Base branch names are checked

- The check runs on the name after a `refs/heads/`, `refs/remotes/origin/` or `origin/` prefix is removed.
- The aim is that git never reads the base name as a command-line option (for example `--upload-pack=...`) or as a refspec (for example `+main:refs/heads/feature-x`).
