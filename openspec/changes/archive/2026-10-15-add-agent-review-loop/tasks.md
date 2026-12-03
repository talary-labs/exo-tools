# Tasks

## 1. Review state version 2

- [x] 1.1 Add the version 2 state model (threads, comments, batches, approval, closed, last agent view) and verify a round trip through the atomic writer keeps every field (unit test)
- [x] 1.2 Upgrade version 1 files on load, refuse versions above 2 without touching the file, and rename unreadable files to `.corrupt-<timestamp>.json`; verify each case with unit tests on temp files
- [x] 1.3 Add the per-review lock around every state change and verify with a unit test that 50 concurrent draft creations all end up in the saved file

## 2. Threads and comments

- [x] 2.1 Create a thread with its first draft: capture the anchor commit by side, read the anchored code from the blob, and validate file, side, lines and body; verify each validation error and a base side anchor with unit tests against a temp repo
- [x] 2.2 Add draft replies, draft edit and draft delete (deleting the last comment deletes the thread), and reject changes to sent comments; verify with unit tests
- [x] 2.3 Add resolve and reopen, rejecting threads with only drafts; verify with unit tests
- [x] 2.4 Add send (all drafts to one feedback batch, clear approval) and approve (approval batch, drafts untouched); verify batch contents, approval clearing and the no-drafts error with unit tests
- [x] 2.5 Build feedback comments (current position or anchor when outdated, code, commit, `replyTo` from the previous comment, sort order); verify a first comment, a reply to the agent and an outdated reply with unit tests

## 3. Re-anchoring

- [x] 3.1 Parse zero-context hunk headers, including missing counts and pure insertions, and verify with unit tests on fixed diff text
- [x] 3.2 Map a line range through the hunks (shift, overlap, insertion inside the range) and verify every scenario of the "Comments stay attached to their code" requirement with table-driven unit tests
- [x] 3.3 Re-anchor all live threads during the review rebuild for head and base sides, following renames and outdating deleted files, with the text check from design.md; verify with unit tests that commit to a temp repo and assert the new positions
- [x] 3.4 Run re-anchoring when the merge base moves after a base fetch and verify with a temp repo test that rebases the branch

## 4. HTTP routes and events

- [x] 4.1 Add `GET /threads`, `POST /threads`, `POST /threads/{threadId}/comments`, `PATCH` and `DELETE /comments/{commentId}`, `PUT /threads/{threadId}/resolved`, `POST /send` and `POST /approve` with the JSON and error codes in design.md; verify each route's success and error responses with in-memory test server tests
- [x] 4.2 Add the new fields to `GET /api/reviews/{id}` (draft count, approval, closed, agent waiting, pull request, per-file open threads and drafts) and verify with a test server test
- [x] 4.3 Return 409 `review-closed` from every write route of a closed review and verify with a test server test
- [x] 4.4 Send `threads-updated`, `agent-status` and `review-closed` on the event stream and verify with a test server test that reads the stream

## 5. Page

- [x] 5.1 Spike drag selection on `@git-diff-view/react` line numbers, then implement click and drag selection per side with the shift-click fallback from design.md; verify the selection logic with Vitest tests
- [x] 5.2 API client and types for threads, comments, send and approve, and verify the types against sample JSON from design.md with Vitest
- [x] 5.3 Render threads under their last line in diffs and in the unchanged file view, expand hidden context around threads, and list outdated threads above the diff; verify placement logic with Vitest
- [x] 5.4 Comment editor, draft styling, edit, delete, reply, resolve and reopen, with Markdown bodies and You and Agent badges; verify with Vitest component tests
- [x] 5.5 Header controls: "Send to agent (N)", "Approve" with the drafts confirmation, approved state and agent activity; verify with Vitest component tests
- [x] 5.6 Tree counts for open threads and the draft marker; verify with Vitest
- [x] 5.7 Handle `threads-updated`, `agent-status`, `review-closed` and reconnects without losing an editor's text, and show the closed state and the lost connection banner; verify with Vitest tests that feed fake events

## 6. MCP server

- [x] 6.1 Add the `ModelContextProtocol` package, run the MCP server on stdio when `branchview` has no arguments, redirect `Console.Out` and all logging to stderr, and start the web server lazily; verify with a unit test that starts the process, lists tools over stdio and finds only JSON-RPC lines on stdout
- [x] 6.2 Launch the browser with redirected output, and skip it when a page for the review is connected; verify the skip rule with a unit test using a fake launcher
- [x] 6.3 Implement `open_review` with the result in design.md, including reopening a closed review and writing the agent view snapshot; verify with unit tests against a temp repo
- [x] 6.4 Implement the feedback queue and `wait_for_feedback` (oldest undelivered first, timeout, progress every 15 seconds, cancellation leaves batches undelivered, closed review error); verify each case with unit tests using a fake time provider
- [x] 6.5 Implement `reply_to_comment` with the resolve flag, unknown thread and empty body errors; verify with unit tests
- [x] 6.6 Implement `refresh_review` (immediate head check, changed files against the snapshot, newly outdated threads); verify with unit tests that commit to a temp repo
- [x] 6.7 Implement `get_review_status` and `close_review`, and the unknown and closed review errors for every tool; verify with unit tests

## 7. Verify

- [x] 7.1 `dotnet test --project test/BranchView.UnitTests`, `npm test` and `npm run build` pass, and `build.ps1` produces a package
- [x] 7.2 With the packed tool registered in Claude Code (`claude mcp add branchview -- branchview`) on a throwaway repo: open a review, send two comments, have the agent commit a fix, reply and resolve, refresh, and approve; check that the threads move or go outdated as expected and the page updates live
- [x] 7.3 Run `openspec validate add-agent-review-loop --strict` and confirm it passes
