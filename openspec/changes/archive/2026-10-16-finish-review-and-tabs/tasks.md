# Tasks

## 1. Server

- [x] 1.1 Finish action that sends drafts as a last batch marked as finishing, or adds a finish batch without drafts; verify with review comment tests
- [x] 1.2 `finished` status and `finished: true` on the last feedback, in waits, peeks and the watcher; verify with waiter and watcher tests
- [x] 1.3 Saved reviews keep their old field names, so earlier review files still load; verify with a state store test
- [x] 1.4 The repo's web address from its remote; verify with tests for Azure DevOps, GitHub, SSH and local remotes
- [x] 1.5 Pull request description and author in the review data; verify with a JSON parsing test
- [x] 1.6 Refetch of pull request comments every five minutes; verify with refresh tests for old and fresh comments

## 2. Skill

- [x] 2.1 Skill and server instructions: `finished`, `finished: true`, then close the review; verify with skill tests

## 3. Page

- [x] 3.1 Finish review with the drafts confirmation and the finished banner; verify with Vitest tests
- [x] 3.2 Two-row header with the repo link, the pull request state badge and the progress on the right, without the merge base; verify with Vitest tests
- [x] 3.3 Pull Request, Changed Files, Whole Repo and Agent Notes tabs that keep the open file; verify with Vitest tests
- [x] 3.4 File list markers for agent, own and pull request comments; verify with Vitest tests

## 4. Check

- [x] 4.1 Run `openspec validate finish-review-and-tabs --strict`
- [x] 4.2 Check the page in Chrome against the dev mock and a real review, and finish a review with a draft
