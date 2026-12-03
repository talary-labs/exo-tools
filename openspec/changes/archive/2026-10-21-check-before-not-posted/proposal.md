# Check before saying not posted

## Why

- An agent wrote replies to the pull request, the developer stopped the command part way, and the agent then put the same text in BranchView labelled "Draft reply for the PR (not posted)". The developer could not tell what was already on the pull request.

## What changes

- The skill tells the agent to call a reply a draft or "not posted" only after it checked the pull request, and to tell the developer which threads a command changed when the command wrote to the pull request, even in part.

## Capabilities

- `agent-skill`: what the agent says about replies that may already be on the pull request.
