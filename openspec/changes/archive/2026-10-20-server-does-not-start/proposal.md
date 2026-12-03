# When BranchView does not start

## Why

- The plugin starts one exact BranchView version. For a few minutes after a release merges, that version is not published yet. If the release fails, it is never published. In both cases BranchView does not start, and the developer does not know why.

## What changes

- The skill tells the agent to find out why BranchView did not start: the version is still being published, or its release failed. The agent tells the developer which one.
- The agent offers to start the newest published version instead, with a warning that it is older, so the developer is not blocked.

## Capabilities

- `agent-skill`: what the agent does when BranchView does not start.
