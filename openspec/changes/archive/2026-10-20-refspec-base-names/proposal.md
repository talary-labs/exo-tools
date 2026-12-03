# Refspec base names

## Why

- A base branch name such as `+main:refs/heads/feature-x` is a refspec. Fetching it could force-update a local branch.
- A review state file whose version is not a whole number, or that cannot be set aside, could fail the load with an unclear error or be lost on the next save.

## What changes

- Base branch names that git would read as a refspec, or that hold text no branch name allows, are refused.
- A state file with a broken version is set aside like any other unreadable file. When it cannot be set aside, the load fails and the file stays.
- The package pipeline also runs when the plugin's `.mcp.json` or the marketplace file changes, so the test that the versions match still runs.

## Capabilities

- `branch-diff`: checked base branch names.
