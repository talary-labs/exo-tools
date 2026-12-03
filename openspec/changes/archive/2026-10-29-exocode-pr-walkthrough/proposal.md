# Proposal

## Why

When the engineer reviews a colleague's pull request in ExoCode, they start from the raw diff. A short walkthrough
first (what the pull request changes and why, then its main changes in reading order) makes the review faster.
ExoCode can already show one; the agent was not told to make it.

## What Changes

- When the engineer reviews someone else's pull request, the agent puts a walkthrough on the page before it waits for
  comments.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exocode-agent-skill`: the walkthrough step for someone else's pull request.

## Impact

- The code skill and the instructions ExoCode gives the agent when it connects. No new tool.
