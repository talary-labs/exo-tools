# Review other people's pull requests

## Why

- Developers often ask the agent to show a colleague's pull request in BranchView. The skill only describes reviews of the developer's own branch, so the agent talks as if it will change the code ("not changing it now").
- When the branch belongs to someone else, the code is not the agent's to change. The feedback goes to the pull request, and only when the developer wants it to.

## What changes

- The skill and the server instructions describe a review of someone else's pull request: the repo is read only, comments are discussion, and the agent posts to the pull request only the comments the developer asks it to post.

## Capabilities

- `agent-skill`: reviewing someone else's pull request.
