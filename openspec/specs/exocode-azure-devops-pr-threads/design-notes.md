# exocode-azure-devops-pr-threads design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Find the branch's pull request

- The pull request is matched on its source branch being the reviewed branch, and on active status.

## Requirement: Read the pull request's comment threads

- A pull request "version" in the spec is an Azure DevOps iteration.
- A thread's lines come from the latest iteration when Azure DevOps thread tracking followed the thread there, and otherwise from the iteration the thread was written on.
- Automatic threads (votes, pushes, status changes) are recognised as threads that hold no text comment.

## Requirement: Threads follow the local branch

- The thread move compares the commit of the pull request's latest iteration with the local branch tip.

## Requirement: When threads are fetched

- The regular check for new commits never calls Azure DevOps.

## Requirement: Regular refetch

- The server does the five-minute refetch when it next checks its open reviews, and only for reviews a page is showing.

## Requirement: Works without Azure DevOps

- Sign-in uses the developer's Azure CLI login (`az`), not the `azure-devops` CLI extension.
