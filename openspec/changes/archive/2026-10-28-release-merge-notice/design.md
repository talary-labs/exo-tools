# Design

## Merged outcome

A watch whose pull request ExoRelease has seen complete yields the outcome `merged`, keyed `merged`, so it is told once
like the others. It is based on the pull request status the watch holds, not on a merge message alone, so older
watches of a commit do not suddenly get a merged notice after the update. When the agent starts a watch of a completed
pull request, the outcome is marked told at once, as for every outcome that happened before the watch.

The notice says that if no pipeline deploys the repo, the change is done at merge. ExoRelease does not decide that on
its own: a pipeline may start minutes after the merge, and the agent can see the lanes.

## Notices go to the session that opened the repo

ExoRelease keeps one saved state for every session. A new process loads every saved repo as a context, so the page can
show them, and before this change every undelivered notice in the state went to whichever agent waited next.

`ExoSession` now has an opt-in filter. `LimitNoticesToAgentContexts` turns it on; `AgentUses(contextId)` lets a
context's notices through. ExoRelease turns it on at start and calls `AgentUses` when a repo is opened. Held-back
notices stay in the state, undelivered, so a later session that opens the repo still gets them. Comments the engineer
sends from the page are not filtered: the engineer wrote them to the agent of this session. The other tools do not turn
the filter on, so nothing changes for them.

## Work item states

ExoRelease never writes work items, so the fix is in the skill and the short loop the server gives the agent: use the
state the team uses for done (usually Closed), read the type's states and ask when unsure, and call get_watch_status
before reporting where a change is.
