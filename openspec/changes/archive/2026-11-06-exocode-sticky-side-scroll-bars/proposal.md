# Proposal

## Why

A wide diff scrolled sideways, but its scroll bar sat under the last line of the file. On a long file the developer
could not see it, so the cut-off code looked out of reach. Azure DevOps shows a bar for each side at the bottom of the
view.

## What Changes

- When a line is wider than its side, each side of the diff shows a horizontal scroll bar that stays at the bottom of
  the view. Scrolling either bar moves both sides together. The inline layout gets one bar.
- No bar shows when every line fits.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-review-page`: long lines scroll sideways with bars that stay in view.

## Impact

- The ExoCode page's diff only.
