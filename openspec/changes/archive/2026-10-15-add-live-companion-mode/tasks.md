# Tasks

## 1. Working tree review (server)

- [x] 1.1 Add `mode` and `modeReason` to the review state and review JSON, with the checked-out default and the fallback; verify with unit tests for each default and the fallback
- [x] 1.2 Build the working tree file list with the three git calls in design.md, writing working tree blobs into the object store; verify with temp repo tests for edit, staged edit, untracked, ignored, deleted and undone edit
- [x] 1.3 Add `uncommitted` per file and `workingTreeVersion`; verify `review-updated` is sent only when the version or head changes
- [x] 1.4 `PUT /api/reviews/{id}/mode` and `branchview open --mode`; verify with endpoint tests including the 409
- [x] 1.5 File watcher with 400 ms debounce, `.git` filtering and the 10 second safety rebuild; verify that 50 saves in one second cause one rebuild

## 2. Comments on uncommitted code (server)

- [x] 2.1 Store `position.blob` and `position.workingTree` for threads made on working tree content; verify with a unit test
- [x] 2.2 Re-anchor from `position.blob`; verify the three scenarios in the review-comments delta (unrelated edit, changed lines, committed unchanged)
- [x] 2.3 Add `workingTree: true` to feedback comments written on uncommitted code; verify with a feedback payload test

## 3. Watcher (server and CLI)

- [x] 3.1 Write, protect and delete the session file; verify write, delete on shutdown and on close, and stale detection
- [x] 3.2 `GET /api/reviews/{id}/feedback/pending` long poll that never marks delivery; verify feedback, approved, none, already waiting, and that `wait_for_feedback` still returns the batch afterwards
- [x] 3.3 `branchview watch` with its lookup, loop, messages and exit codes; verify each scenario in the feedback-watch spec with an in-process server

## 4. MCP and skill

- [x] 4.1 `open_review` `mode` argument and `mode`, `modeReason`, `watchCommand` in its result; verify with tool tests
- [x] 4.2 Update the server instructions and the skill file with both loops; verify the instructions name `branchview watch` and every loop tool

## 5. Page

- [x] 5.1 Mode switch in the header with the disabled state and reason; verify with Vitest component tests
- [x] 5.2 Uncommitted dot in the tree; verify with a Vitest test
- [x] 5.3 Keep the open file and scroll position on `review-updated`; verify with a Vitest test
- [x] 5.4 Dev mock support for mode, `uncommitted`, `workingTreeVersion` and the mode route

## 6. Verify

- [x] 6.1 `build.ps1` passes and produces a package
- [x] 6.2 On a throwaway repo: open in working tree mode, save edits and see them within 3 seconds, comment on uncommitted code, run `branchview watch` in the background, send, and confirm the watcher ends and `wait_for_feedback` returns the comment
- [x] 6.3 Run `openspec validate add-live-companion-mode --strict`
