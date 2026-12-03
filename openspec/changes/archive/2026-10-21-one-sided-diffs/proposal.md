# One-sided diffs

## Why

- In the side by side layout, a new file shows an empty left side and a deleted file shows an empty right side. The empty half wastes the width of the page.

## What changes

- A new or deleted file shows its lines in one column, whatever layout the developer chose. The layout choice is not offered for such a file, because it changes nothing.

## Capabilities

- `review-page`: how a new or deleted file is shown.
