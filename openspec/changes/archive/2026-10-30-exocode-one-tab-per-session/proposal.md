# Proposal

## Why

When the agent opened a second pull request in the same session, ExoCode opened a second browser tab. The engineer
already had a page with the review list, so the new tab was not needed.

## What Changes

- When a review page of the session is open, `open_review` for another review switches that page to the new review.
  No new browser tab opens.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-agent-review-tools`: `open_review` reuses the open page.

## Impact

- ExoCode's `open_review` tool and its page.
