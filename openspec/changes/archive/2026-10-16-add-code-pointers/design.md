# Design

## Context

The review page already routes by `/reviews/{id}?file=<path>`, highlights selected lines for comments, re-anchors threads from a stored blob to the current blob, and gets live updates over Server-Sent Events. The server lives in the agent's MCP process, so its port changes with every agent session. This change adds pointer links and short-lived agent notes on top of those pieces.

## Goals / Non-Goals

**Goals**

- One click from the chat to the exact lines, with or without an agent note.
- Notes that never leak into feedback, never outlive the session and cannot flood the review.

**Non-Goals**

- Links that survive a new agent session. The port changes, so old links stop working. That matches "one conversation".
- Notes written by the developer. The developer already has comments.

## Decisions

### Link format

```
http://127.0.0.1:<port>/reviews/<reviewId>?file=<path>&lines=<start>-<end>&side=head|base[&note=<noteId>]
```

- `file` is URL-encoded except `/`. `lines` may be a single number. `side` defaults to `head`.
- The link never carries the token. The browser already holds the HttpOnly cookie from the review link the agent opened.
- `open_review` returns `pointerLinkPattern`, the same address with `{path}`, `{start}`, `{end}` placeholders, so the agent can write plain links without a tool call.

### Serving the page without a token

Today every request without the token gets 401, including the page itself. Requests for the page shell (`GET /reviews/...` and static files under `/assets`) are now served without the token; they hold no review data. Every `/api` route still needs the token, and the `Host` check is unchanged. When the page gets 401 from the API it shows "Open this review from the agent's review link first." instead of the review. This handles a pointer link opened in a browser that never opened the review.

### Note store

Notes live in memory in the review registry, per review, never in the state file:

```
{ id: "n_3", file, side, startLine, endLine, text, blob, createdAt }
```

- `blob` is the file's blob on that side when the note is made (a commit blob, or a working tree blob when working tree mode is on), so notes re-anchor exactly like threads.
- Ids count up per review from `n_1`.
- Limit 20 notes per review per process. Text 1 to 1,000 characters, Markdown, shown with the same safe renderer as comments.
- Re-anchoring runs when notes are read, from `blob` to the current blob, using the existing re-anchor steps. A note whose lines changed keeps its last known lines and gets `changed: true` plus the code it was written on.

### HTTP routes

- `GET /api/reviews/{id}/notes` returns `{ "notes": [ { id, file, side, startLine, endLine, text, createdAt, changed, code } ] }`, newest first, positions current.
- `GET /api/reviews/{id}/notes/{noteId}` returns one note, or 404 `{ "error": "note-not-found" }` (for example after a restart).
- `POST /api/reviews/{id}/threads` gains optional `replyToNote: "n_3"`. The thread is created on the note's current lines and side, and its first comment carries `replyTo { source: "agent-note", author: "Agent", body: <note text> }`. That `replyTo` travels in the feedback payload as for Azure DevOps replies.
- SSE event `notes-updated` with `{ reviewId, count }` when a note is added, so the notes list count stays current. Notes are never drawn into the diff from this event.

### MCP tool

`point_at(reviewId, file, startLine, endLine?, side = "head", note?)`:

- Validates that the file exists on that side and that the lines are inside it; otherwise refuses with a message naming the file or the line count.
- Without `note`: returns `{ url }` only and stores nothing (a convenience; the agent can also build the link from the pattern).
- With `note`: stores the note and returns `{ url, noteId, notesLeft }`. At the limit it refuses with "Note limit reached for this session (20). Use plain links, or point at an earlier note's link."
- Does not open the browser.

### Agent guidance

Added to the server instructions and the skill:

- Point only at code you are discussing in this answer. Prefer plain links. Add a note only when an explanation belongs next to the code.
- Keep to a few links per answer. Never annotate files just to summarise them.
- Notes are for this conversation only. Anything the developer must act on later belongs in the chat or a commit, not a note.

### Page

- On load and on `popstate`, read `file`, `lines`, `side` and `note`. Open the file (switching the tree to whole repo for unchanged files), scroll the first line into the middle of the view, and highlight the range with a distinct pointer colour, separate from the comment selection colour.
- With `note`, fetch it and show a note card under the last line: an "Agent note" badge, the text, a "Code changed since this note" label when `changed`, and a Reply box. Reply posts a thread with `replyToNote` and turns the card into the normal thread view.
- "Agent notes (N)" in the header opens a list, newest first. Picking one sets the address as its link would.
- A click in the diff outside the range, opening another file, or Esc clears the highlight and card and removes the pointer parameters with `history.replaceState`.
- A 404 note shows "This note is from an earlier session." and still highlights the lines from the link.

## Risks / Trade-offs

- Serving the page shell without a token reveals that a BranchView server runs on that port to local processes. It holds no review data, and the port is already reachable locally, so this adds little.
- Terminals that do not make links clickable reduce the value. Windows Terminal, VS Code and iTerm2 handle plain `http://` links.
- A cap of 20 notes is a guess. It is one constant and can change with use.
