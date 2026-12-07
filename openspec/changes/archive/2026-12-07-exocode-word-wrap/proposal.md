# Proposal

## Why

A reviewer of a Markdown file must scroll sideways to read each paragraph, because the lines view keeps every line on
one row. The preview wraps, but the developer cannot comment there. A reviewer asked for wrapping in the lines view.

## What Changes

- A "Wrap" control at the top right of every file shown as lines. On, long lines continue on the next rows.
- The choice is off at first, applies to every file, and is remembered.
- While lines wrap in the side by side diff, the centre line keeps its place and cannot be dragged.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-review-page`: long lines can wrap; the scroll, remembered settings and centre split rules name the choice.

## Impact

The ExoCode page only. No change to comments, to what the agent receives, or to saved reviews.
