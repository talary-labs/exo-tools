# Proposal

## Why

AI agents now write most of our code, and the first time a human reads that code is just before it merges to the default branch. That merge does not always go through a pull request, so there is often no good place to read the change. We need a fast, local way to read exactly what a branch will bring into the default branch, file by file, before it merges.

## What Changes

- A developer can open a review of any local branch from the command line. The review opens in their browser.
- The review shows the files the branch changes compared with the repo's default branch, the same set of files a pull request would show.
- The default branch is whatever the repo says it is (for example `main` or `master`). The developer can name a different base branch.
- The developer browses the changes in a folder tree, as in the Azure DevOps and GitHub pull request file views, and reads one file at a time as a side-by-side or inline diff with syntax colours.
- The developer can switch the tree to show the whole repo and read any unchanged file.
- The developer can tick each changed file as viewed. The ticks are kept between sessions and clear when the file changes again.
- The page refreshes by itself when new commits land on the branch.
- The page warns when the base branch could not be brought up to date, and when the branch has uncommitted changes that the review does not show.
- Only the developer's own browser on the same machine can open the review.

## Capabilities

### New Capabilities

- `branch-diff`: which branch and base are compared, which files count as changed, and what content is shown for each side.
- `review-page`: the browser page a developer uses to read a review: folder tree, diff, whole-repo browsing, viewed ticks and live refresh.
- `local-review-server`: how a review is started from the command line and how access to it is limited to the local developer.

### Modified Capabilities

None.

## Impact

- New .NET 10 tool project, new React web app, new unit test project.
- Needs `git` on the developer's machine.
- Reads the developer's repos and never changes them, apart from a private review state file inside the repo's git folder.
