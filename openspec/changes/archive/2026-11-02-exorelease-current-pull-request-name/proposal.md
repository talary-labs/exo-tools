# Proposal

## Why

ExoRelease named a watched pull request by the title it had when the watch started. When the engineer renamed the pull
request, the page kept the old name.

## What Changes

- While a watched pull request is active, the watch takes the pull request's current name on each refresh. It uses
  the read ExoRelease already does to see whether the pull request merged, so it reads nothing more.
- A rename after the merge is not seen, and threads and notices keep the name they were made with.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-watch`: an active pull request's watch keeps its current name.

## Impact

- ExoRelease's session only.
