# Design

## Who holds a branch

The session file `<git-dir>/branchview/<branch>.server.json` already names the process that serves the branch's review (pid, port, token, start time). It becomes the record of who holds the branch:

- No file, or a file written by this process: this process may open the review.
- A file written by another process that is still running: that process holds the branch.
- A file written by a process that has ended: nobody holds the branch.

"Still running" also compares the process start time with the time the file was written, so a new process that reuses an old pid does not count as the holder.

The browser tab plays no part. Closing it leaves the server and the review running.

## Refusing

`open_review` and `branchview open` check the holder before they load the review state. When another process holds the branch, they fail with a message that says when that session started and how to take it over. The MCP message tells the agent to ask the developer first.

## Taking over

`open_review` with `takeOver: true` (or `branchview open --take-over`) skips the refusal. Before it loads the review state from disk, the new process starts its web server and writes the session file with its own pid. From that moment the old process no longer holds the branch, so the state the new process loads is the last one the old process saved.

## The old process

The old process finds out in two places:

- Before every save it reads the session file. If another running process holds the branch, it does not save. It marks the review taken over, and the change fails with `review-taken-over`. This guard is what keeps the new session's comments safe.
- The 2 second refresh loop checks each review the same way. When the review was taken over, it marks it taken over, closes it in memory only (never on disk, which now belongs to the new session), releases waiting agents, stops the file watcher and publishes `review-closed` with `takenOver: true`.

A taken-over review answers every change and every wait with `review-taken-over`. Its message tells the agent not to reopen the review unless the developer asks. `branchview watch` in the old session already ends with "no review" when the review stops answering.

The old process never deletes the session file, because it belongs to the new process. Deleting already checks the pid.

If the old agent opens the review again (because the developer asked), the old process drops its taken-over copy and opens the review afresh from disk, with the same refusal and take-over rules.

## Race

A save the old process started just before the new process wrote the session file can still land after the new process loaded the state. The window is the time of one file write, and the change made in it is lost. This is accepted.

## Alternatives

- One shared server for all sessions: less memory, but the server must outlive the session that started it, and every session must route its agent through it. Too big for the problem.
- A lock file held open by the process: stronger, but the session file already carries the pid and is already cleaned up, and the save guard covers the same risk.
