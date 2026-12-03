# Tasks

## 1. Solution scaffold

- [x] 1.1 Create `BranchView.slnx`, `global.json` (SDK 10.0.x, Microsoft Testing Platform runner), `Directory.Build.props` (net10.0, nullable, warnings as errors) and `Directory.Packages.props`, with `nuget.config` pointing at nuget.org only
- [x] 1.2 Create the tool project `src/BranchView` (Web SDK, `PackAsTool`, command `branchview`), with a build target that runs the web build when `wwwroot/index.html` is missing
- [x] 1.3 Create `test/BranchView.UnitTests` (xUnit v3, Shouldly, NSubstitute) and a temp git repo test helper
- [x] 1.4 Create `src/BranchView.Web` (Vite, React 18, TypeScript strict, Vitest) building into the tool's `wwwroot`
- [x] 1.5 Add `build.ps1` that builds the web app, runs unit tests and web tests, and packs the tool into `./artifacts`

## 2. Git layer

- [x] 2.1 Git runner with the non-interactive environment, UTF-8 output and clear errors on non-zero exit
- [x] 2.2 Find the repo root, git folder, checked-out branch, and check a branch exists
- [x] 2.3 Find the default branch with the remote, `main` and `master` fallbacks, and the error when none exists
- [x] 2.4 Fetch the base with a timeout and report a stale base on failure
- [x] 2.5 Merge base and the changed file list with status, old path, blob ids, binary flag and large flag
- [x] 2.6 Read content by blob id, with the binary and large rules
- [x] 2.7 Whole-tree listing and the uncommitted file count
- [x] 2.8 Unit tests for every scenario in the `branch-diff` spec, against temp repos

## 3. Reviews and state

- [x] 3.1 Review id from repo root and branch
- [x] 3.2 Review state file in the git folder with atomic writes
- [x] 3.3 Viewed ticks keyed by blob id, so a changed file loses its tick
- [x] 3.4 Head polling every 2 seconds that rebuilds the review and raises an update
- [x] 3.5 Unit tests for id, state round trip, tick clearing and update on a new commit

## 4. Web server and command line

- [x] 4.1 Kestrel on 127.0.0.1 port 0, token, host check, token cookie and redirect
- [x] 4.2 The HTTP endpoints in design.md, including Server-Sent Events, and the `index.html` fallback
- [x] 4.3 `branchview open` with its options, browser launch, printed address and errors for no repo and unknown branch
- [x] 4.4 Unit tests for the host check, token check, cookie redirect and endpoint responses (in-memory test server)

## 5. Page

- [x] 5.1 API client and types matching the HTTP contract
- [x] 5.2 Header with branch, base, merge base, viewed count and warnings
- [x] 5.3 Folder tree with changed and whole-repo modes, joined single-child folders, filter and folder counts
- [x] 5.4 File pane: diff in side-by-side and inline, read-only code for unchanged files, large and binary states
- [x] 5.5 Viewed tick on each file in the tree and in the file pane
- [x] 5.6 Selected file in the address, first changed file by default
- [x] 5.7 Live refresh from Server-Sent Events, keeping the open file when it still exists
- [x] 5.8 Vitest tests for tree building, joining, filtering and counts

## 6. Verify

- [x] 6.1 `dotnet test` and `npm test` pass, `build.ps1` produces a package
- [x] 6.2 Run `branchview open` against a real repo and check the page in a browser
