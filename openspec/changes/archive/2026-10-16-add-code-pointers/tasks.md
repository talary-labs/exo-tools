# Tasks

## 1. Server

- [x] 1.1 Serve the page shell and `/assets` without the token while every `/api` route still needs it; verify with security tests for both
- [x] 1.2 In-memory note store per review with ids, the 20 note cap and the 1,000 character limit; verify with unit tests including the cap
- [x] 1.3 Re-anchor notes on read from their stored blob, with `changed` and `code`; verify the unrelated edit and changed lines scenarios on temp repos, in committed and working tree content
- [x] 1.4 `GET /notes`, `GET /notes/{noteId}` and the `notes-updated` event; verify with endpoint tests including 404 after a new registry
- [x] 1.5 `replyToNote` on thread creation, carried into feedback as `replyTo` with source `agent-note`; verify with a feedback payload test and that notes alone are never sent

## 2. MCP and skill

- [x] 2.1 `point_at` tool with validation, plain and note forms and the cap message; verify with tool tests
- [x] 2.2 `pointerLinkPattern` in the `open_review` result; verify with a tool test
- [x] 2.3 Pointer guidance in the server instructions and the skill file; verify the instructions name `point_at` and the restraint rule

## 3. Page

- [x] 3.1 Read pointer parameters, open the file (whole repo for unchanged files), scroll and highlight in a pointer colour; verify with Vitest tests for changed, unchanged and out-of-range lines
- [x] 3.2 Note card with badge, text, changed label and Reply that creates a thread with `replyToNote`; verify with Vitest component tests
- [x] 3.3 "Agent notes (N)" list fed by `GET /notes` and `notes-updated`; verify with a Vitest test
- [x] 3.4 Clearing the pointer on click elsewhere, another file or Esc; the "open from the review link first" state on API 401; the "earlier session" state on note 404; verify with Vitest tests
- [x] 3.5 Dev mock routes for notes and a mock route that adds an agent note

## 4. Verify

- [x] 4.1 `build.ps1` passes and produces a package
- [ ] 4.2 With Claude Code connected: ask it to explain one function of a throwaway repo with a pointer link and one note; click both links from the terminal and check the highlight and note; reply to the note, send, and check the agent receives the reply with the note text
- [x] 4.3 Run `openspec validate add-code-pointers --strict`
