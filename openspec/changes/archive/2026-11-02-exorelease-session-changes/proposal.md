# Proposal

## Why

ExoRelease began per repo, but a session now follows changes across several repos and worktrees. Its header listed
repos, so a worktree whose watches had all stopped stayed as an empty "Nothing is watched" entry, and the engineer could
not pick a pull request from the header. After a merge, the change tab showed only the pipelines of the pull request's
own repo, not the pipelines in other repos that those runs started.

## What Changes

- The header's drop-down lists the session's watched changes, such as "PR 114473 · Point the SLO alerts at ADX", under
  their repo. A repo with nothing watched is one entry of its own.
- Every worktree of one Azure DevOps repo is the same repo in the session.
- A repo whose watches all stopped leaves the session's list until the agent opens it again.
- After a merge, a watch also follows the runs of other pipelines in the project that the change's runs started through
  a pipeline trigger, and the ones those started.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-watch`: the runs that carry the change follow pipeline triggers; the header lists the watched changes.
- `exorelease-pipelines`: one repo per Azure DevOps repo, whatever worktree opens it.

## Impact

- ExoRelease's session, its Azure DevOps reads (one more read of the project's triggered runs while a merged change is
  watched) and its page header.
