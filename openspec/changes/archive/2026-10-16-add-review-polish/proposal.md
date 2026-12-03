# Proposal

## Why

With comments, the agent loop and pull request threads in place, BranchView does what it is for. It is not yet comfortable to use every day: reviewing means a lot of mouse work, big branches feel slow, the agent has to guess the review loop from the tool descriptions, and a new developer has no written way to install it, connect it to Claude Code or find out why pull request comments are missing. Several developers use macOS, and nothing has checked that the tool works there.

## What Changes

- Keyboard shortcuts for the common review moves: next and previous file, next and previous comment thread, tick as viewed, comment on the selected lines, save, cancel, and a help overlay that lists them.
- Branches with many files or very long diffs stay quick to open and to move through.
- A Claude Code skill, kept in the repo and printed by `branchview skill`, tells the agent how to run the review loop from opening the review to stopping on approval.
- A README covers installing the tool from a local package, connecting it to Claude Code, using it, and the plan to publish it to an Azure Artifacts feed later.
- `branchview doctor` checks git, the Azure CLI and the Azure CLI login, and says which features will work.
- The tool works on macOS as it does on Windows: paths, browser launch and every external command.

## Capabilities

### New Capabilities

- `review-shortcuts`: the keyboard shortcuts on the review page and their help overlay.
- `agent-skill`: the instructions shipped for the agent, how they are read, and what loop they describe.
- `tool-setup`: installing the tool, connecting it to Claude Code, checking the machine with `branchview doctor`, and running on Windows and macOS.

### Modified Capabilities

- `review-page`: added requirements for staying responsive on large branches and long files. Existing page requirements do not change.

## Impact

- Page: a keyboard layer, a virtualised file tree, and content loaded only when needed.
- Tool: two new commands, `branchview skill` and `branchview doctor`, and an embedded copy of the skill.
- Repo: a README and a skill folder.
- No change to the HTTP contract or the agent tools, apart from the agent connection now also stating the loop in its server instructions.
