# Proposal

## Why

The developer reviews a branch while the agent keeps changing it. The Changed Files tab shows the whole branch at
once, so it does not answer the question the developer asks most after a reply from the agent: what did the agent
just change? Azure DevOps and GitHub answer it with a Commits view on the pull request. ExoCode has none.

## What Changes

- A Commits tab lists the branch's commits since the base, newest first, with the short id, the subject, the author,
  when it was made and how many files it changed. Uncommitted changes show as a first "Not committed" row.
- Commits made since the developer last opened the tab are marked new.
- Choosing a commit shows only that commit's changes, with a way back to all commits. The address keeps the choice.
- The list follows the branch live.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-review-page`: a Commits tab, and its place among the tabs.

## Impact

- ExoCode server: a commits list, the files of one commit, the content of a given version of a file, and a saved
  "last seen" commit per review.
- ExoCode page: the Commits tab and its commit view.
