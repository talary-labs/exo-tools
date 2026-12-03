# Tasks

## 1. az runner and detection

- [x] 1.1 Parse `origin` addresses for the four Azure DevOps forms in design.md, with URL decoding and `.git` removal, and return none for other hosts; verify with table-driven unit tests including `https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection`
- [x] 1.2 Add the az runner: executable resolution (direct `python.exe -X utf8 -IBm azure.cli` next to `az.cmd` on Windows, `az.cmd` fallback, `az` elsewhere), argument list, environment, 30 second timeout; verify resolution with unit tests over a fake file system
- [x] 1.3 Classify az failures into `az-missing`, `extension-missing`, `not-logged-in` and `error` from exit code and stderr; verify with unit tests over captured stderr samples

## 2. Pull request, iterations and threads

- [x] 2.1 Find the active pull request with `az repos pr list` (newest by creation date) and build its web address; verify with unit tests over recorded JSON
- [x] 2.2 Read the latest iteration with `az devops invoke` on `pullRequestIterations`; verify with a unit test over recorded JSON
- [x] 2.3 Read threads with `$iteration=<latest>` and parse them: drop deleted threads, deleted and non-text comments, map statuses, map right and left positions to sides and lines, strip the leading `/`, detect Overview and file-level threads; verify with unit tests over recorded JSON that includes the two automatic threads of pull request 111709 and inline threads like those of pull request 110096
- [x] 2.4 Apply the bot rule (descriptor `svc.` or `s2s.`, empty unique name, `[bot]`, `Build Service`); verify with unit tests over recorded authors
- [x] 2.5 Record the JSON fixtures for 2.1 to 2.4 by running the read-only `az` commands in design.md against pull requests 111709 and 110096 of `Contoso.Cargo.Inspection`, removing nothing but personal data the tests do not need; never run any write command against that repo or its pull requests

## 3. Placement and cache

- [x] 3.1 Place Azure DevOps threads on local code with the re-anchoring steps from `add-agent-review-loop`, fetching `origin <branch>` once when the iteration commit is missing; verify with temp repo unit tests for equal commits, shifted lines, changed lines and a missing commit
- [x] 3.2 Keep the per-review snapshot: fetch on open, on agent refresh and on the refresh route, join a running fetch, keep old threads on failure, never call az from the head poll; verify with unit tests using a fake az runner that counts calls
- [x] 3.3 Re-place cached threads on a head move without calling az; verify with a unit test
- [x] 3.4 Store developer and agent replies and the local resolved flag for Azure DevOps threads in the state file, and keep a thread with local comments when Azure DevOps stops returning it; verify with unit tests

## 4. HTTP and MCP

- [x] 4.1 Add `pullRequest` and `azureDevOps` to `GET /api/reviews/{id}`, Azure DevOps threads to `GET /threads`, and the `POST /azure-devops/refresh` route; verify JSON shapes with in-memory test server tests and a fake az runner
- [x] 4.2 Accept Azure DevOps thread ids in the reply and resolve routes and reject edits and deletes of Azure DevOps comments; verify with test server tests
- [x] 4.3 Send `azure-devops-updated` and `threads-updated` with reason `azure-devops`; verify with a test server test that reads the stream
- [x] 4.4 Fill `pullRequest` and `azureDevOps` in `open_review` and `refresh_review`, accept `ado_` ids in `reply_to_comment`, count Azure DevOps threads in `get_review_status`; verify with unit tests and a fake az runner
- [x] 4.5 Build feedback comments for Azure DevOps threads with `replyTo` source `azure-devops`, `threadUrl`, and null location fields for Overview threads; verify with unit tests
- [x] 4.6 Verify with a unit test that no code path calls an `az` command other than `repos pr list` and `devops invoke` with `--http-method GET`

## 5. Page

- [x] 5.1 Pull request link, draft label, refresh button with spinner and last fetch time in the header; verify with Vitest component tests
- [x] 5.2 Notice row for each `azureDevOps.state`, dismissible per session, hidden for `ok` and `not-azure-devops`; verify with Vitest
- [x] 5.3 Overview panel with its count and links to files; verify with Vitest
- [x] 5.4 Azure DevOps badge, bot badge, status label, discussion link and folding by status on thread rows; verify with Vitest component tests

## 6. Verify

- [x] 6.1 `dotnet test --project test/BranchView.UnitTests`, `npm test` and `npm run build` pass
- [x] 6.2 Read-only check against pull request 111709: clone `Contoso.Cargo.Inspection` into a temp folder (so no state file lands in `C:\dev\Contoso.Cargo.Inspection`), check out the pull request's source branch, run `branchview open`, and confirm the header links PR 111709, the two automatic threads are not shown and a draft reply stays local; run no command that writes to Azure DevOps or pushes to the remote
- [x] 6.3 Put a fake `az` that fails with "Please run 'az login'" first on `PATH`, open a review of the temp clone, and confirm the review works and the `az login` notice is shown
- [x] 6.4 Run `openspec validate add-azure-devops-pr-threads --strict` and confirm it passes
