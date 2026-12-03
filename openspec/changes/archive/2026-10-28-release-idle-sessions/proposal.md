# Proposal

## Why

The job is to watch a change without slowing the engineer's machine. Every Claude session starts its own ExoRelease,
and each one loaded the saved repos and watches and read Azure DevOps on a timer, every 30 seconds while a change was
watched, even in sessions that never opened ExoRelease. With six sessions open that was six copies reading the same
pipelines. Each copy also kept the details of every finished run it had ever read, so its memory grew all day.

## What Changes

- Only the session that opened ExoRelease reads Azure DevOps on its own. Other sessions read nothing until the agent
  opens ExoRelease there.
- ExoRelease keeps the details of only the runs it still shows, so its memory stays flat.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-pipelines`: keeping the pipelines fresh happens only in the session that has ExoRelease open.

## Impact

- `ReleasePoller` and `ReleaseSession` in ExoRelease; their unit tests.
