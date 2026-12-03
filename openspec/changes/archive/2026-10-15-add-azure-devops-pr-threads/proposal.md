# Proposal

## Why

When a branch already has a pull request in Azure DevOps, colleagues and review bots leave comments there. Today the developer reviewing with BranchView cannot see those comments next to the code, and cannot easily ask the agent to deal with them. The developer ends up switching between two review pages and copying remarks across.

## What Changes

- When the reviewed branch has an active pull request in Azure DevOps, the review shows that pull request's comment threads alongside the developer's own.
- Threads on a file and line are shown in the diff at that line. Threads that are not on a file, and threads whose code can no longer be found, are listed in an Overview panel.
- Each Azure DevOps thread shows its author, its Azure DevOps status (active, fixed, won't fix, closed, by design, pending) and an Azure DevOps badge. Comments from bots and service accounts get a bot badge.
- Automatic entries such as vote changes and new pushes are left out.
- The developer can reply to any Azure DevOps thread. The reply goes to the agent in the next batch, never to Azure DevOps. The agent can reply too, and its reply also stays in BranchView.
- When the local branch has moved on from what the pull request last saw, the threads are moved to the matching local lines, or marked outdated when their code changed.
- The header links to the pull request, and the agent gets the link when it opens the review.
- Threads are fetched when the review opens, when the agent refreshes it, and when the developer presses a refresh button.
- When the repo is not on Azure DevOps, the `az` command line tool is missing, or the developer is not logged in, the page shows a small notice and works without pull request comments.
- BranchView never writes anything to Azure DevOps.

## Capabilities

### New Capabilities

- `azure-devops-pr-threads`: finding the branch's pull request, reading its comment threads, showing them in the review, placing them on the local code, replying to them locally, and what happens when Azure DevOps cannot be reached.

### Modified Capabilities

None. The comment, agent tool and page behaviour that this change extends is described in the new capability.

## Impact

- Needs the Azure CLI with its `azure-devops` extension, logged in, for pull request comments. Everything else works without it.
- Reads from Azure DevOps through the `az` command line tool only.
- The review data, the thread list, the feedback sent to the agent and the `open_review` result gain pull request fields. Nothing existing changes meaning.
