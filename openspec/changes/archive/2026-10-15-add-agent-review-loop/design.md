# Design

## Context

`add-branch-diff-viewer` builds the read-only viewer: the `branchview open` command, the local web server with its token and host checks, the git layer, the 2 second head polling loop, the review state file (version 1, viewed ticks only) and the page. This change adds comments and the agent loop on top of it. Every route, event and rule in that change's design stays as it is; this design only adds to it.

See proposal.md for why. The requirements are in the three spec deltas of this change.

## Goals / Non-Goals

**Goals**

- One process serves the agent over MCP on stdio and the developer over HTTP, sharing one in-memory set of open reviews.
- A wait call that can last ten minutes without the MCP client timing it out, and that never loses or repeats a batch.
- Comments that survive new commits, renames and restarts.

**Non-Goals**

- Azure DevOps threads (next change, `add-azure-devops-pr-threads`). This design leaves room for them: thread `source`, comment author `kind`, `replyTo.source` and the review's `pullRequest` field.
- Keyboard shortcuts, the agent skill and `branchview doctor` (change `add-review-polish`).
- Several developers on one review. There is one developer and one agent per review.
- Comments on a single character range inside a line. Comments are on whole lines.

## Decisions

### Process model

`branchview` with no arguments now runs the MCP server instead of printing help. `branchview open` keeps working as in the previous change.

- The MCP server uses the official C# SDK (`ModelContextProtocol` package from nuget.org, pinned in `Directory.Packages.props`), hosted with the generic host: `AddMcpServer().WithStdioServerTransport().WithTools<ReviewTools>()`.
- The web server is a separate `WebApplication` held by a singleton that starts it on first use, behind a `SemaphoreSlim`, so concurrent `open_review` calls start it once. Both hosts share one `ReviewRegistry` (the open reviews, keyed by review id) through the same singleton instances.
- Stdout protection, in this order at startup in MCP mode: the SDK's stdio transport opens the raw stdout stream itself; then `Console.SetOut(Console.Error)` so any stray `Console.WriteLine` lands on stderr; all logging providers are configured with `LogToStandardErrorThreshold = LogLevel.Trace`; ASP.NET Core's own logging for the web host uses the same console settings.
- Child processes never inherit stdout. Git already runs through CliWrap with captured output. The browser launcher (`UseShellExecute` on Windows, `open` on macOS, `xdg-open` elsewhere) runs with stdout and stderr redirected and discarded on macOS and Linux, because a launched process that writes to an inherited stdout would corrupt the protocol stream.
- The process ends when stdin closes (the SDK ends the host); the web server stops with it.

Alternative considered: a second process for the web server talking to the MCP process over a socket. Rejected: it adds a protocol between our own processes for no gain, and the user asked for one process.

### MCP tools

All tools are methods on one class, registered with `[McpServerToolType]` and `[McpServerTool(Name = "...", UseStructuredContent = true)]`, so each result is returned both as structured content with an output schema and as JSON text. Errors are returned as tool errors (`isError: true`) with a one-sentence message; the SDK does this when the method throws `McpException`.

Every tool that takes `reviewId` fails with `Review <id> is not open in this BranchView session. Call open_review first.` when the id is not in the registry, and with `Review <id> is closed. Call open_review to reopen it.` when the review is closed (except `get_review_status`, which reports `closed: true`).

`open_review`

```json
{
  "type": "object",
  "properties": {
    "repoPath": { "type": "string", "description": "Absolute path of the repo or any folder inside it." },
    "branch": { "type": "string", "description": "Branch to review. Defaults to the checked-out branch." },
    "base": { "type": "string", "description": "Branch to compare against. Defaults to the repo's default branch." }
  },
  "required": ["repoPath"]
}
```

Result:

```json
{
  "reviewId": "a1b2c3d4e5f6",
  "url": "http://127.0.0.1:53211/reviews/a1b2c3d4e5f6?token=...",
  "branch": "feature/x",
  "base": "main",
  "head": "47be001c...",
  "fileCount": 12,
  "openThreads": 0,
  "pullRequest": null,
  "browserOpened": true
}
```

`pullRequest` is always `null` in this change; the next change fills it with `{ "id", "title", "url" }`. The browser is opened only when no page for this review is connected to the event stream (the SSE subscriber count for the review is zero), so calling `open_review` twice does not open a second tab. Opening a closed review sets `closed` to false and restarts its head polling.

`wait_for_feedback`

```json
{
  "type": "object",
  "properties": {
    "reviewId": { "type": "string" },
    "timeoutSec": { "type": "integer", "minimum": 1, "maximum": 3600, "default": 600 }
  },
  "required": ["reviewId"]
}
```

Results, one of:

```json
{ "status": "feedback", "batchId": "b_0003", "sentAt": "2026-10-15T10:12:03Z", "head": "47be001c...", "comments": [ /* FeedbackComment */ ] }
{ "status": "approved", "approvedAt": "2026-10-15T10:40:00Z", "head": "9c1e2f07..." }
{ "status": "pending", "waitedSec": 600, "openDrafts": 2 }
```

FeedbackComment:

```json
{
  "threadId": "t_7f3a9c2b1d",
  "commentId": "c_19bd02e4aa",
  "file": "src/Orders/OrderService.cs",
  "side": "head",
  "lines": [40, 42],
  "commit": "47be001c...",
  "code": "if (order is null)\n{\n    throw new ArgumentNullException(nameof(order));",
  "body": "Use a guard clause.",
  "outdated": false,
  "replyTo": null
}
```

- `side` is `head` (branch side) or `base` (merge base side). `commit` is the commit the line numbers refer to: the branch commit for `head`, the merge base for `base`.
- For a live thread, `file`, `lines`, `commit` and `code` are the thread's current position. For an outdated thread they are the original anchor and `outdated` is `true`.
- `replyTo` is `null` for the first comment of a thread. For a later comment it is the comment just before it in the thread: `{ "source": "branchview", "author": "Agent", "body": "..." }` (`author` is `Agent` or `You`). The next change adds `source: "azure-devops"` with the Azure DevOps display name as `author`.
- Comments are ordered by file path (ordinal, case-insensitive), then start line, then creation time.
- `file`, `side`, `lines`, `commit` and `code` are typed as nullable so threads without a file (next change) fit the same shape.

`reply_to_comment`

```json
{
  "type": "object",
  "properties": {
    "reviewId": { "type": "string" },
    "threadId": { "type": "string" },
    "body": { "type": "string", "description": "Markdown." },
    "resolved": { "type": "boolean", "description": "true resolves the thread, false reopens it, omit to leave it." }
  },
  "required": ["reviewId", "threadId", "body"]
}
```

Result: `{ "threadId": "t_7f3a9c2b1d", "commentId": "c_5be0c1d2ff", "resolved": true }`. The reply is stored with author `agent`, state `sent` and the current branch commit, then `threads-updated` is sent.

`refresh_review`

Input `{ "reviewId": "..." }`. Runs the head check now instead of waiting for the poll, rebuilds the review if the head moved (which re-anchors threads and sends the SSE events), then compares the review's files with the `lastAgentView` snapshot in the state file.

```json
{
  "reviewId": "a1b2c3d4e5f6",
  "previousHead": "47be001c...",
  "head": "9c1e2f07...",
  "fileCount": 12,
  "changedFiles": [ { "path": "src/a.cs", "status": "modified" } ],
  "outdatedThreads": ["t_7f3a9c2b1d"]
}
```

`changedFiles` holds files whose head blob differs from the snapshot, files new to the review and files no longer in the review (status `removed-from-review`). `outdatedThreads` holds threads that became outdated since the snapshot. `open_review` and `refresh_review` both write a new snapshot `{ head, files: { path: headBlob } }` after answering.

`get_review_status`

Input `{ "reviewId": "..." }`.

```json
{
  "reviewId": "a1b2c3d4e5f6",
  "branch": "feature/x",
  "head": "9c1e2f07...",
  "viewed": 5,
  "total": 12,
  "openDrafts": 2,
  "sentBatches": 3,
  "undeliveredBatches": 0,
  "openThreads": 4,
  "resolvedThreads": 6,
  "outdatedThreads": 1,
  "approved": false,
  "closed": false,
  "pageConnected": true
}
```

`close_review`

Input `{ "reviewId": "..." }`. Sets `closed: true` in the state, stops head polling for the review, completes any pending wait with a closed error, sends `review-closed`. Result `{ "reviewId": "a1b2c3d4e5f6", "closed": true }`.

### Waiting for feedback

Each open review owns a `FeedbackQueue`: the state file's `batches` list (each with a `deliveredAt`, `null` until handed over) plus an in-memory signal. The signal is a `TaskCompletionSource` created with `RunContinuationsAsynchronously`. Sending a batch or approving appends to `batches`, saves the state, completes the current signal and replaces it with a new one. All of this runs under the review's lock (a `SemaphoreSlim(1)` that also guards every other state change).

`wait_for_feedback` runs this loop:

1. Under the lock, take the oldest batch with `deliveredAt == null`. If there is one, set `deliveredAt`, save, send `agent-status`, and return it (a `feedback` batch becomes the `feedback` result, an `approval` batch becomes the `approved` result). Otherwise take a reference to the current signal.
2. Outside the lock, `await Task.WhenAny(signal.Task, Task.Delay(next progress tick), Task.Delay(remaining timeout))` with the call's `CancellationToken`.
3. On a progress tick (every 15 seconds), report progress and go back to 2. On the signal, go back to 1. On the timeout, return `pending`. On cancellation, throw `OperationCanceledException` without touching `deliveredAt`.

Because a batch is marked delivered only in step 1, under the lock and after the cancellation check, a cancelled wait never marks a batch, and two concurrent waits never receive the same batch. The state file keeps undelivered batches across restarts, so a batch sent while the agent was busy or before a restart is still handed over.

Progress: the tool method takes the SDK's `IProgress<ProgressNotificationValue>`, which sends `notifications/progress` only when the request carried a `progressToken`. Each tick reports `progress` = seconds waited, `total` = timeout, `message` = "Waiting for the developer's review (2 drafts in progress)". The MCP specification lets a client reset its request timeout when progress arrives, which is what keeps a ten minute call open. Clients that send no progress token get no notifications; the agent then sets a lower `timeoutSec`.

The page learns the agent's state through the `agent-status` event: `waiting: true` when a wait starts, `waiting: false` when it returns, with `lastDeliveredBatchId` so the page can say the agent is working on the comments.

Alternative considered: return immediately and have the agent poll `get_review_status`. Rejected: it burns agent turns and tokens while the developer reads code.

### Review state file, version 2

Same file and atomic write as version 1. All state changes for a review go through its lock and are saved before the HTTP response or tool result is returned.

```json
{
  "version": 2,
  "branch": "feature/x",
  "viewed": { "src/a.cs": "8ab686e..." },
  "threads": [
    {
      "id": "t_7f3a9c2b1d",
      "source": "branchview",
      "file": "src/a.cs",
      "side": "head",
      "anchor": { "commit": "47be001c...", "file": "src/a.cs", "startLine": 40, "endLine": 42, "code": "..." },
      "position": { "commit": "9c1e2f07...", "startLine": 43, "endLine": 45 },
      "outdated": false,
      "outdatedAt": null,
      "resolved": false,
      "createdAt": "2026-10-15T10:05:00Z",
      "comments": [
        {
          "id": "c_19bd02e4aa",
          "author": "developer",
          "body": "Use a guard clause.",
          "state": "sent",
          "commit": "47be001c...",
          "batchId": "b_0003",
          "createdAt": "2026-10-15T10:05:00Z",
          "updatedAt": "2026-10-15T10:05:00Z"
        }
      ]
    }
  ],
  "batches": [
    { "id": "b_0003", "kind": "feedback", "createdAt": "2026-10-15T10:12:03Z", "head": "47be001c...", "commentIds": ["c_19bd02e4aa"], "deliveredAt": null }
  ],
  "approval": null,
  "closed": false,
  "lastAgentView": { "head": "47be001c...", "files": { "src/a.cs": "8ab686e..." } }
}
```

- `anchor` never changes after the thread is created. `position` is where the thread is now; it is `null` once `outdated` is `true`. `file` is the current path (it follows renames).
- `author` is `developer` or `agent`. `state` is `draft` or `sent`; agent comments are always `sent`. `batchId` is set when a draft is sent.
- `batches[].kind` is `feedback` or `approval`. An approval batch has empty `commentIds`. `approval` is `{ "at", "head" }` while the review is approved; sending a feedback batch sets it back to `null`.
- Ids are a prefix plus 10 random lowercase hex characters (`t_`, `c_`); batch ids are `b_` plus a 4 digit sequence per review.

Loading: read `version`. Version 1 is upgraded in memory by keeping `branch` and `viewed` and adding empty `threads` and `batches`, `approval: null`, `closed: false`, `lastAgentView: null`; it is written as version 2 on the next save. A version above 2 fails the open with "This review was saved by a newer BranchView. Update the tool." and the file is left alone. A file that is not valid JSON is renamed to `<branch-slug>.corrupt-<yyyyMMddHHmmss>.json` and the review starts empty, with a warning on stderr.

### Re-anchoring on new commits

Runs inside the review rebuild that the head polling loop (or `refresh_review`) already performs when the head moves, and also when the merge base moves after a base fetch. It runs before `review-updated` and `threads-updated` are sent.

For each thread with `outdated == false`:

1. Pick the old and new commit for the thread's side: for `head`, `position.commit` and the new head; for `base`, `position.commit` and the new merge base. If they are equal, stop.
2. Find the file in the new commit: `git diff --raw -z -M --no-abbrev <old> <new>` (one call per review per side, cached for all threads). No entry for the path means the blob is unchanged: update `position.commit` and stop. A delete means outdated. A rename gives the new path and both blob ids.
3. If the blob ids are equal, update `file` and `position.commit` and stop.
4. Diff the two blobs: `git diff --no-color --no-ext-diff --unified=0 <old blob> <new blob>`. Parse every hunk header `@@ -a[,b] +c[,d] @@` (a missing count means 1).
5. For the thread's range `[s, e]`, the thread is outdated when any hunk with `b > 0` overlaps `[s, e]` (old lines `a` to `a + b - 1`), or when any hunk with `b == 0` inserts lines strictly inside the range (`s <= a < e`, since `-a,0` inserts after old line `a`).
6. Otherwise shift both ends by the sum of `d - b` over every hunk that ends before the range: hunks with `b > 0` and `a + b - 1 < s`, and hunks with `b == 0` and `a < s`.
7. Check: the new lines' text read from the new blob must equal the old lines' text. If not (a parsing bug), mark outdated rather than show the thread on the wrong code.

A thread marked outdated gets `position: null` and `outdatedAt`, and stays outdated. Threads on unchanged files (whole-repo mode) are `head` side threads and go through the same steps.

The same steps, with commits as input, are used by the next change to place Azure DevOps threads that were written on a different commit.

Alternative considered: match the commented code text in the new file. Rejected: repeated code (usings, braces, blank lines) gives false matches, and git's diff already says exactly which lines changed.

### HTTP contract additions

Same rules as before: camelCase JSON, forward slashes, token and host checks on every route, 404 for an unknown review, thread or comment. New for this change: every write route returns 409 with `{ "error": "review-closed" }` when the review is closed, and 400 with `{ "error": "<code>", "message": "..." }` for invalid input.

`GET /api/reviews/{id}` gains:

```json
{
  "draftCount": 3,
  "approval": null,
  "closed": false,
  "agentWaiting": true,
  "pullRequest": null,
  "files": [ { "path": "src/a.cs", "openThreads": 2, "hasDrafts": true } ]
}
```

(Only the new fields are shown; `files[]` keeps every field from before.)

`GET /api/reviews/{id}/threads` returns every thread in the review:

```json
{
  "threads": [
    {
      "id": "t_7f3a9c2b1d",
      "source": "branchview",
      "file": "src/a.cs",
      "side": "head",
      "startLine": 43,
      "endLine": 45,
      "anchor": { "commit": "47be001c...", "file": "src/a.cs", "startLine": 40, "endLine": 42, "code": "..." },
      "outdated": false,
      "resolved": false,
      "comments": [
        {
          "id": "c_19bd02e4aa",
          "author": { "kind": "developer", "name": "You" },
          "body": "Use a guard clause.",
          "state": "sent",
          "commit": "47be001c...",
          "createdAt": "2026-10-15T10:05:00Z",
          "updatedAt": "2026-10-15T10:05:00Z"
        }
      ]
    }
  ]
}
```

`startLine` and `endLine` are `null` for an outdated thread. `author.kind` is `developer` or `agent` (`name` `You` or `Agent`); the next change adds `azure-devops`.

`POST /api/reviews/{id}/threads` starts a thread with one draft:

```json
{ "file": "src/a.cs", "side": "head", "startLine": 40, "endLine": 42, "body": "Use a guard clause." }
```

Returns 201 with the thread. The server sets `anchor.commit` (head or merge base by side), reads `anchor.code` from that commit's blob, and validates: `file` is in the review (or the tree, for side `head`); side `base` only for files that exist at the merge base; `1 <= startLine <= endLine <= line count`; `body` not blank and at most 20,000 characters. Errors: `invalid-file`, `invalid-side`, `invalid-lines`, `invalid-body`.

`POST /api/reviews/{id}/threads/{threadId}/comments` with `{ "body": "..." }` adds a developer draft reply. Returns 201 with the comment.

`PATCH /api/reviews/{id}/comments/{commentId}` with `{ "body": "..." }` edits a draft. Returns 200 with the comment; 409 `{ "error": "not-a-draft" }` for a sent comment.

`DELETE /api/reviews/{id}/comments/{commentId}` deletes a draft and returns 204; deleting the last comment of a thread deletes the thread. 409 `not-a-draft` for a sent comment.

`PUT /api/reviews/{id}/threads/{threadId}/resolved` with `{ "resolved": true }` returns 204. 409 `{ "error": "thread-has-only-drafts" }` when the thread has no sent comment.

`POST /api/reviews/{id}/send` with an empty body turns every draft into `sent`, creates one `feedback` batch, clears `approval`, signals the queue. Returns 200 `{ "batchId": "b_0004", "commentCount": 3 }`; 409 `{ "error": "no-drafts" }` when there are none.

`POST /api/reviews/{id}/approve` with an empty body creates an `approval` batch and sets `approval`. Drafts are left alone (the page asks for confirmation before calling). Returns 200 `{ "approvedAt": "...", "head": "..." }`.

There is no HTTP route for agent replies; the agent replies only through `reply_to_comment`.

### Server-Sent Events additions

On the existing stream `GET /api/events?review=<id>`:

| Event | Data | Sent when |
| --- | --- | --- |
| `threads-updated` | `{ "reviewId": "...", "reason": "agent-reply" \| "resolved" \| "drafts" \| "sent" \| "reanchored" }` | any thread or comment changes, from the page, the agent or a rebuild |
| `agent-status` | `{ "reviewId": "...", "waiting": true, "lastDeliveredBatchId": "b_0003" }` | a wait starts or returns |
| `review-closed` | `{ "reviewId": "..." }` | `close_review` |

`review-updated` keeps its meaning (head moved) and is also sent on approval and on reopen. The page refetches `/threads` on `threads-updated` and `/api/reviews/{id}` on `review-updated`. Events carry no thread bodies, so a missed event is repaired by the next refetch; the page also refetches both after the `EventSource` reconnects.

### Page

- Line selection: a pointer-down on a line number cell starts a selection on that side, pointer-over extends it, pointer-up opens the editor under the last line. The diff component's own add-widget button covers the single-line click. Line number cells are found by event delegation on the diff container. The selection cannot cross sides or hunks with a gap.
- Threads are rendered through the diff component's per-line extension rows (`extendData` keyed by side and line, `renderExtendLine`). Hidden context around a thread is expanded on load.
- Unchanged files (Shiki view) get the same gutter behaviour and render threads as rows under their last line.
- Draft comments use a yellow background from a CSS variable with light and dark values. Bodies are Markdown rendered with `react-markdown` without raw HTML.
- Resolved threads render as one row (first 80 characters of the first comment, author badge, "Resolved"), expanded on click.
- The editor text of an open, unsaved editor lives in component state keyed by thread or position, so a refetch that re-renders threads does not drop it.
- The connection banner shows after the `EventSource` reports an error and the next `GET /api/reviews/{id}` also fails.

## Risks / Trade-offs

- [Claude Code may time out a long tool call when the client does not send a progress token] → `timeoutSec` lets the agent wait in shorter rounds, and a `pending` result is a normal outcome the agent loops on. The README in `add-review-polish` documents `MCP_TOOL_TIMEOUT`.
- [The diff component may not expose line number cells in a stable way for drag selection] → task 5.1 starts with a spike against `@git-diff-view/react`; fallback is click on the first line then shift-click on the last line.
- [A batch is marked delivered just before the MCP response is lost on the wire] → rare on a local pipe. `get_review_status` shows sent batches, and the developer can resend.
- [Re-anchoring calls git once per moved thread file] → one `--raw` call per side per rebuild and one blob diff per changed file with threads; cheap at review sizes.
- [The state file grows with long reviews] → comments are small text; no pruning in this change.

## Migration Plan

State files of version 1 are upgraded on first read and written as version 2 on the next change. Rolling back to the earlier tool would fail to read version 2 files; the developer can delete `<git-dir>/branchview/<branch-slug>.json` to start over. No other migration.
