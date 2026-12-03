# Tasks

## 1. Server

- [x] 1.1 Save explanations with the review state, follow their steps to the current code, and enforce the limits; verify with unit tests
- [x] 1.2 `explain` tool, and `point_at` without a note; both tell the open page and return `pageOpen`; verify with tool tests
- [x] 1.3 Routes to list and dismiss explanations and to reply to a step; verify with API tests
- [x] 1.4 Remove notes from the server; verify with the unit tests

## 2. Page

- [x] 2.1 Explanations section on the Conversation tab, with Dismiss; verify with page tests
- [x] 2.2 Step notes under their lines in the diff and the code view, with Reply; verify with page tests
- [x] 2.3 Pointer bar for lines and explanations; verify with page tests
- [x] 2.4 Tree counts, the Comments filter and the tab count include explanations; verify with page tests
- [x] 2.5 Remove notes from the page; verify with the page tests

## 3. Instructions

- [x] 3.1 Skill and server instructions: explain code with `explain`, one chat line, plain locations when a page is open; verify with skill tests

## 4. Check

- [x] 4.1 Run `openspec validate agent-explanations --strict`
