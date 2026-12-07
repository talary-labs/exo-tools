# Proposal

## Why

A reviewer reads a Markdown file best in the preview, but must leave it to comment, and then finds the place again in
the raw lines. The owner tried comments in the preview and chose to keep them.

## What Changes

- Each heading, paragraph, list item, table row and code block of the preview has a comment control.
- A comment made there is on the branch lines the piece comes from.
- The preview shows the threads, new comments and explanation notes of those lines under the piece.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-review-page`: comments and threads in the Markdown preview.

## Impact

The ExoCode page, and the shared Markdown renderer, which now lets a tool draw some elements itself. No change to how
comments are saved or to what the agent receives.
