# Design

- `ExoSession.FinishAsync` runs the tool's `OnFinish` hook, then sets `Finished` and raises a `finished` change. It is
  not saved: a tool that restarts before the agent closes the session starts unfinished, which costs nothing.
- `POST /api/finish` (platform conversation routes) sends the drafts first, when there are any, then finishes.
- `AgentFeedback` tells the agent once: a pending batch or notice comes back with `finished: true`; with nothing
  pending it returns the status `finished`. `PeekAsync` says `finished` until then, so `exorelease watch` and
  `exoinvestigate watch` end on it.
- ExoRelease's hook stops every watch and clears its snapshots, pipeline lists and timelines. The poller already reads
  nothing without an open watch.
- ExoInvestigate has no hook: an investigation is finished with its own outcome, so the session ends and the
  investigations stay saved.
- `@exo/ui` `FinishButton` holds the inline confirm (as ExoCode's), and the "Finished. Claude is wrapping up." state.
  The session views carry `finished` so a reloaded page shows it.
- ExoCode keeps its own Finish review: its feedback and review model are its own, and the behaviour already matches.
