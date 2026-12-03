# Tasks

## 1. Server

- [x] 1.1 Holder check from the session file, with the process start time; verify with session file tests for running, ended and reused pids
- [x] 1.2 Refuse an open held by another session, and take over by writing the session file before loading; verify with registry tests
- [x] 1.3 Save guard and refresh check that mark a review taken over, close it in memory, release waiters and publish `review-closed`; verify with registry tests that the saved file is unchanged
- [x] 1.4 `review-taken-over` errors on changes and waits, and `takenOver` in the review data; verify with API and waiter tests
- [x] 1.5 Reopen of a taken-over review loads afresh from disk; verify with a registry test

## 2. MCP, CLI and skill

- [x] 2.1 `takeOver` on `open_review` and the refusal message; verify with a tool test
- [x] 2.2 `branchview open --take-over`; verify with a CLI test
- [x] 2.3 Skill and server instructions: ask the developer before taking over; verify the instructions mention it

## 3. Page

- [x] 3.1 Taken-over banner and read-only page, from the event and from the review data; verify with Vitest tests

## 4. Check

- [x] 4.1 Two real processes on one throwaway repo: refuse, take over, old page and old agent see it
