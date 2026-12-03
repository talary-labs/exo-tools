# Proposal

## Why

Feedback from a review of a branch in a linked worktree:

- The header named the worktree folder, which is named after the branch, instead of the repo.
- The branch and the base were plain text, so the developer could not open them on Azure DevOps.
- The agent asked for `origin/main` as the base. BranchView refused it, so the agent made a local branch `review-base/origin-main` to use instead. That branch went stale, and its odd name showed in the header.
- The agent opened the review in committed mode, so uncommitted edits were hidden although the branch was checked out.
- The file list could not be narrowed to the files that have comments.
- The tab badges did not say what they count, and the Pull Request tab came first although the developer mostly works in the files.

## What Changes

- The header names the repo as its web host names it, else by the repo's main folder, with the Azure DevOps mark for an Azure DevOps repo.
- The branch and the remote base open their web pages in a new window.
- A base named with its remote, such as `origin/main`, means the same branch as `main`.
- The agent instructions leave the mode out in both loops, so a checked-out branch shows its working tree, and tell the agent never to make a branch to use as the base.
- A checkbox on Changed Files and Whole Repo shows only files with comments of any kind.
- Each tab badge explains its count on hover, and the Pull Request tab comes last.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `review-page`: header names, branch links, tab order, badge hints and the comment filter.
- `branch-diff`: a base named with its remote.
- `agent-review-tools`: both loops leave the mode out.

## Impact

- Server: repo name and base name. Page: header, tabs, file list. Skill and server instructions.
