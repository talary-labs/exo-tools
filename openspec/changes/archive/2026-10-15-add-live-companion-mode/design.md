# Design

## Context

Reviews today compare the branch tip commit against the merge base, refresh on a 2 second head poll, and deliver feedback only through the blocking `wait_for_feedback` MCP tool. The server lives inside the MCP process that Claude Code starts, and also inside `branchview open`. This change adds a working tree mode and a background watcher, and keeps everything else as it is.

## Goals / Non-Goals

**Goals**

- Show uncommitted and untracked changes against the default branch, updated within 3 seconds of a save.
- Let the agent chat normally and still react to comments as soon as they are sent.
- Keep one delivery path for feedback: `wait_for_feedback`.

**Non-Goals**

- A long-lived server that outlives the agent session. The page still says "BranchView is not running" when the session ends.
- A helper agent that sorts or answers comments.

## Decisions

### Review mode

The review state gains `mode`: `workingTree` or `committed`. It is chosen when the review opens (MCP `open_review` argument `mode`, CLI `branchview open --mode`), defaulting to `workingTree` when the reviewed branch is checked out in this working tree and `committed` otherwise. Asking for `workingTree` on a branch that is not checked out falls back to `committed` with `modeReason: "branch-not-checked-out"`. The review id does not change with the mode; switching keeps threads and ticks.

`PUT /api/reviews/{id}/mode` with `{ "mode": "committed" }` switches and returns 204, or 409 `{ "error": "branch-not-checked-out" }`.

`GET /api/reviews/{id}` gains `mode`, `modeReason` (null or a code) and `workingTreeVersion` (null in committed mode). `head` stays the branch tip commit. Each file gains `uncommitted: true` when its working tree blob differs from its blob at the branch tip.

### Building the working tree review

Uses the same merge base as today. Three git calls per build:

| Step | Command |
| --- | --- |
| Tracked changes | `git diff --raw -z -M --no-abbrev <merge base>` (no second commit, so git compares with the working tree) plus `--numstat` for binary flags, as one call |
| Untracked files | `git ls-files --others --exclude-standard -z` |
| Working tree blobs | `git hash-object -w --stdin-paths` for every changed or untracked path whose working tree blob is unknown (`git diff --raw` reports all zeros for it) |

Writing the blobs into the object store (`-w`) is the key choice. Every later step (content by blob id, viewed ticks keyed by blob, thread anchors, re-anchoring with `git diff -U0 <old blob> <new blob>`) then works unchanged for uncommitted content. The cost is loose objects that nothing references; `git gc` removes them after its normal grace period. Alternative considered: reading content from disk and keeping a separate snapshot store for anchors. Rejected because it doubles the content and re-anchoring paths.

`workingTreeVersion` is the SHA-1 of the sorted `path:blob` list. The server sends `review-updated` only when it changes (or `head` changes).

### Refresh trigger in working tree mode

A `FileSystemWatcher` on the repo root, with subdirectories, schedules a rebuild 400 ms after the last event (a debounce, so a burst of saves gives one rebuild). Events under `.git` are ignored except `HEAD`, `index` and `refs`. The existing 2 second head poll stays. A rebuild also runs every 10 seconds as a safety net for lost watcher events (for example a buffer overflow on a large checkout). Paths ignored by git cause a rebuild that finds nothing new; that is cheap and keeps the watcher simple.

### Comments on uncommitted code

A thread created on working tree content stores the working tree blob in its position (`position.blob`) with `position.workingTree: true`, alongside the branch tip commit. Re-anchoring diffs from `position.blob` to the file's current blob, whichever mode the file is now in. When uncommitted content is committed unchanged, the blob id is the same, so the thread does not move. In the feedback payload `commit` stays the branch tip commit and a new field `workingTree: true` marks comments written on uncommitted code.

### Session file for the watcher

When a process opens a review it writes `<git-dir>/branchview/<branch-slug>.server.json`:

```json
{ "version": 1, "pid": 12345, "port": 59836, "token": "...", "reviewId": "d95c7a612889", "startedAt": "..." }
```

Written to a temp file then renamed. On macOS and Linux the file mode is 600. On Windows the file inherits the user's permissions from the repo's git folder. The file is deleted on normal shutdown and when the review closes. A reader treats it as stale when the pid is not running or the server does not answer.

### Pending feedback route

`GET /api/reviews/{id}/feedback/pending?waitSec=60` is a long poll (`waitSec` 1 to 120) that never marks anything delivered. It answers at once when an undelivered batch exists, else when one arrives, else after `waitSec`:

- `{ "status": "feedback", "batchId": "b_0004", "commentCount": 2 }`
- `{ "status": "approved" }`
- `{ "status": "none" }` (timeout)

It uses the same per-review signal as `wait_for_feedback`, so both wake on the same send.

### The watch command

`branchview watch [--repo <path>] [--review <id>]`:

1. Finds the repo root (default: current folder) and the session file for the checked-out branch, or for `--review` by scanning the session files.
2. Calls the pending route with the token header in a loop of 60 second polls until it gets `feedback` or `approved`.
3. Prints one line to stdout and exits 0:
   - `BranchView: 2 comments waiting in review d95c7a612889. Call wait_for_feedback with reviewId d95c7a612889.`
   - `BranchView: review d95c7a612889 approved. Call wait_for_feedback with reviewId d95c7a612889 to finish.`
4. Exits 2 with `BranchView is not running.` when the session file is stale or the server stops answering, and 3 with `No BranchView review is open for this repo.` when no session file exists.

The command holds no feedback; it only says that some is waiting. That keeps one delivery path and means a killed watcher loses nothing.

### MCP changes

- `open_review` gains `mode` (optional). Its result gains `mode`, `modeReason` and `watchCommand`, for example `branchview watch --repo "C:/dev/app" --review d95c7a612889`.
- The server instructions (and `AgentSkill.LoopSummary`) describe two loops:
  - **Pre-merge loop** (unchanged): open, wait, fix, commit, reply, refresh, wait, stop on approved.
  - **Live companion loop**: open in working tree mode, run `watchCommand` as a background command, keep chatting. When the watcher ends, call `wait_for_feedback` (it returns at once), make the changes, reply to each comment, then start the watcher again. Commit only when the developer asks. On approved, stop the watcher loop.

### Page

- A mode switch in the header ("Working tree" / "Committed"), disabled with the reason when the branch is not checked out. The choice is sent to the server, so it holds for the agent too.
- An "uncommitted" dot on tree rows with `uncommitted: true`.
- On `review-updated`, refetch as today, keeping the open file and its scroll position.

## Risks / Trade-offs

- Loose objects from `hash-object -w` grow the git folder between `git gc` runs. Each save writes only the changed files, so growth is the size of the edits.
- A file watcher on a repo with huge ignored folders (`node_modules`) sees many events. The debounce and the cheap rebuild keep this bounded; a later change can filter ignored paths before scheduling.
- The watch command depends on the agent harness waking the session when a background command ends. Claude Code does this. Other agents may need to poll instead; the pending route supports that.
