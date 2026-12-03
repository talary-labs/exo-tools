# Design

## Context

See proposal.md. `ReleasePoller` ticks every 30 seconds in every ExoRelease process and refreshes every repo in the
saved state; `ReleaseSession` loads that state at start whether or not the session ever claims it.
`ReleaseSession.completedTimelines` caches the timeline of every completed run it read and is never pruned.

## Goals / Non-Goals

**Goals:** no Azure DevOps reads from an ExoRelease that this session never opened; a timeline cache bounded by the
runs read last.

**Non-Goals:** starting the process lazily or sharing one process between sessions; that is the separate install
change.

## Decisions

- `ReleaseSession.Claimed` (true once `Claim` ran) gates the poller: an unclaimed session skips its tick. `open_release`
  and `exorelease open` claim, so the session the developer works in keeps polling. Reading on a tool call is unchanged.
- After each read, timelines of runs no longer in the read are dropped from the cache. The read already holds every run
  the map and the overview show, so nothing shown is lost; a run that comes back is read again.

## Risks / Trade-offs

- [The agent calls `get_watch_status` in a session that never opened ExoRelease] → It reads on that call, as before, and
  still does not poll afterwards; the skill opens ExoRelease first.
