# Design

## A folder per Claude session

Claude Code gives every program it starts the session's id in `CLAUDE_CODE_SESSION_ID`. The Exo tools and the
`exorelease watch` or `exoinvestigate watch` command the agent runs in its shell both get it, so both find the same
folder. `SessionFolders.For(toolFolder, id)` gives `<tool folder>\sessions\<id>`. The id stays the same across
`/reload-plugins`, so a restarted tool finds its work.

Without an id (an older Claude Code, or a tool started by hand) the tool's folder itself is used. That is also where
the state from before this change lives, so it shows as an earlier session named `shared`.

The claim file stays, inside the session folder. It still stops two processes of the same session from writing at
once, and the watcher command still reads it to find the server.

## Moving work between sessions

Work moves; it is never copied. Moving takes the item out of the earlier session's saved state and saves that state
again, then adds it here. So one item is never in two sessions, and a later bring-in cannot duplicate it.

- ExoRelease moves a watch with its follow-ups, told outcomes, classifications and the threads on the watch or its
  stages (item type `watch` with the watch id, or `stage` with a ref that starts with the watch id). Bringing one in
  from the page also adds its repo when this session has not opened it. Undelivered notices are not moved: the told
  outcomes move with the watch, so nothing is told twice, and anything new is told by this session.
- ExoInvestigate moves an investigation with its threads and undelivered notices. Its files (evidence rows, report)
  live in `<tool folder>\investigations\<id>`, outside any session folder, so moving never touches them and pruning a
  session does not delete them.
- An earlier session whose claim names a running process is never read for moving. `watch_change` then makes a new
  watch here; the page shows the item with its button turned off.

## Saved queries

They are a library across investigations, so they live in `<tool folder>\saved-queries.json`. Each change reads the
file again under a lock, changes it and saves it, so a query another session saved meanwhile is kept. On first use
the file is seeded from queries saved in older state files.

## Pruning

At claim, session folders unchanged for 30 days that no running process holds are deleted. The shared folder is never
pruned.

## Alternatives

- One claim per watch or investigation in a shared store. Rejected: several processes would write one file, and each
  item would need its own claim and take-over.
- A folder per process. Rejected: a reload would lose the work.
