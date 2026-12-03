# Proposal

## Why

The job is "where is my change?". Watching a release of Contoso.Cargo.Inspection, the developer found the page
confusing: it listed every pipeline of the repo and every watch together, drew three CICD rows for one change (the run
that released it and two later runs), showed pipelines that never ran for the change, and lost the pull request a merge
commit came from. A change could also only be watched after its pull request completed, so the early part of its
journey, the PR checks, was missed.

## What Changes

- Two jobs, kept apart. "Where is my change?" is the watch, ExoRelease's main page. "How are my repo's pipelines?" is a
  separate Repo pipelines tab.
- The pull request is the main thing to watch. It can be watched while it is still active: its validation run is the
  first lane, and once it completes the watch follows its merge commit through CI/CD to Prod.
- A commit is the fallback, for a direct push. A commit that merged a pull request is watched as that pull request.
  A branch tip is never watched, because it moves.
- The map shows one lane per pipeline that ran for the change. Later runs that also carry the change collapse into one
  line on their pipeline's lane, such as "Also in 1.0.127, 1.0.128".
- The repo's other watches sit in a small list beside the map; picking one shows only that one.
- The agent's `open_release` no longer returns every pipeline, and `watch_change` takes an active pull request. The
  skill says to watch the pull request first.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-watch`: what a watch follows (an active or completed pull request, else a commit), how later runs show,
  the banner of a pull request not merged yet, and the watch as the main page with its list of other watches.
- `exorelease-pipelines`: the pipelines move to their own Repo pipelines tab; Watch from a row opens the watch page.
- `exorelease-agent-tools`: what `open_release` returns and what `watch_change` takes.

## Impact

- ExoRelease server: a watch can wait for its pull request's merge; the pull request's status is read on refresh.
- ExoRelease page: a Change tab (default) with the map and the list of watches, a Repo pipelines tab, lanes with "Also
  in".
- MCP tool descriptions and results, and `plugins/exo/skills/release/SKILL.md`.
