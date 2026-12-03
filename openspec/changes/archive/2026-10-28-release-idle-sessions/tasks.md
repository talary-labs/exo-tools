# Tasks

## 1. ExoRelease

- [x] 1.1 Poll only in a session that claimed ExoRelease; verify with a unit test that an unclaimed session reads nothing
- [x] 1.2 Drop cached timelines of runs no longer read; verify with a unit test
- [x] 1.3 Update the design notes

## 2. Checks

- [x] 2.1 Run the ExoRelease unit tests and `openspec validate --specs`

## Workflow follow-up

- Archive with `openspec archive release-idle-sessions` and commit.
