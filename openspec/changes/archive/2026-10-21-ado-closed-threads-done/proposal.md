# Azure DevOps closed threads are done

## Why

- A thread that is Closed or Fixed in Azure DevOps still shows on the Conversation tab as waiting or with the agent, because BranchView only counts its own Resolve. The developer must resolve it a second time to move it.
- A folded Azure DevOps thread shows its status as a small tag at the far right, so the developer misses that it is Closed.

## What changes

- A thread closed in Azure DevOps (Fixed, Won't fix, Closed or By design) counts as done on the Conversation tab, and the developer can dismiss it.
- A folded Azure DevOps thread shows "Azure DevOps" and its status first, as an open thread does.

## Capabilities

- `review-page`: which threads are done, and the folded row of an Azure DevOps thread.
