# Tasks

## 1. Server

- [x] 1.1 Name the repo from its web address, else from its main folder for a linked worktree; verify with builder tests
- [x] 1.2 Read `origin/<branch>`, `refs/remotes/origin/<branch>` and `refs/heads/<branch>` as the branch name of a named base; verify with builder tests

## 2. Page

- [x] 2.1 Azure DevOps mark next to an Azure DevOps repo name; links on the branch and the remote base; verify with header tests
- [x] 2.2 Tabs in the order Changed Files, Whole Repo, Agent Notes, Pull Request, with a hint on each badge; verify with page tests
- [x] 2.3 "Only files with comments" checkbox above the file list; verify with a page test

## 3. Instructions

- [x] 3.1 Skill and server instructions: leave the mode out in both loops, never make a branch for the base; verify with skill tests

## 4. Check

- [x] 4.1 Run `openspec validate header-links-and-comment-filter --strict`
- [ ] 4.2 Reinstall the tool and open the worktree review again; check the repo name, the links and the filter
