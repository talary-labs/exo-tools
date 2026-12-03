# Proposal

## Why

ExoCode has Finish review: one press ends the review, and Claude wraps up. ExoRelease had no such end. The engineer
could only stop one watch at a time, and Claude's background watcher and the tool's reads of Azure DevOps went on.
The engineer wants one way to finish, the same in every Exo tool.

## What Changes

- Every Exo tool has Finish in its header. It asks first, ends the session's work, sends any drafts, and tells Claude.
- ExoRelease stops every watch of the session and stops reading Azure DevOps.
- ExoInvestigate keeps unfinished investigations saved for a later session.
- Claude closes the session and sums up each item in the chat.
- ExoCode keeps its Finish review, which is the same pattern.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exo-design-ethos`: every tool can be finished.
- `exo-session`: what finishing does in each tool.

## Impact

- `Exo.Platform` session, feedback, watcher command and a `/api/finish` route; `@exo/ui` Finish button; ExoRelease
  and ExoInvestigate pages and skills.
