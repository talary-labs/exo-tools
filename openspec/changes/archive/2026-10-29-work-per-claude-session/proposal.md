# Proposal

## Why

ExoRelease and ExoInvestigate kept one store of work for every Claude session on the machine. Every session saw every
repo, watch and investigation, and news about one session's watch reached the agent of another. Only one session at a
time could use each tool. The engineer wants each Claude session to run its own copy of each tool, which watches only
what that session asked for, as ExoCode already does per branch.

## What Changes

- ExoRelease and ExoInvestigate keep each Claude session's work apart. A new session starts empty.
- After a reload of the plugins in the same session, the work is still there.
- Work an earlier session left is listed on the page, and the engineer can bring it into this session. When the agent
  watches the same change, or opens the same investigation, it moves here on its own, with its follow-ups and threads.
- Work a running session holds stays with it. Two sessions can watch the same change, each on its own.
- Saved queries stay shared by every session.
- Old sessions' work is deleted 30 days after it last changed.
- ExoCode does not change: a review still belongs to its branch.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exo-session`: work belongs to the Claude session, with a way to bring in earlier work.
- `exoinvestigate-evidence`: saved queries are shared by every session.

## Impact

- `Exo.Platform` state: a folder per Claude session.
- ExoRelease and ExoInvestigate: where state is saved, moving work between sessions, the page lists.
- Existing state stays readable: it shows as earlier work.
