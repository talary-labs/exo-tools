# Design

## Context

`add-agent-review-loop` adds threads, drafts, batches, the MCP tools, the version 2 state file and the re-anchoring algorithm. This change adds a second source of threads, Azure DevOps, read through the `az` command line tool. It extends the HTTP contract of both earlier changes and never changes an existing field's meaning.

See proposal.md for why. The requirements are in `specs/azure-devops-pr-threads/spec.md`.

Facts checked read-only against pull request 111709 and recent completed pull requests in `Contoso.Cargo.Inspection`:

- `az repos pr list --source-branch <short name>` finds the pull request; the result's `sourceRefName` is `refs/heads/<branch>`.
- Pull request 111709 has 3 iterations; each has `sourceRefCommit.commitId` and `commonRefCommit.commitId`.
- Pull request 111709 has only 2 threads, both automatic push entries (`commentType: "system"`, a `CodeReviewThreadType` property, no `status`). It is a good test for the filter, but it has no inline threads; pull request 110096 does.
- Inline threads carry `threadContext.filePath` with a leading `/`, and `rightFileStart` / `rightFileEnd` as `{ line, offset }`. Build bot comments come from "Project Collection Build Service (contoso)" with an empty `uniqueName` and a `descriptor` starting with `svc.`. People have descriptors starting with `aad.`.
- On Windows, `az` is `az.cmd`, which runs `..\python.exe -IBm azure.cli %*`. Because of `-I`, `PYTHONIOENCODING` is ignored and any character outside cp1252 (for example an emoji in a comment) is dropped with "Unable to encode the output with cp1252 encoding". Running `python.exe -X utf8 -IBm azure.cli ...` directly returns full UTF-8.

## Goals / Non-Goals

**Goals**

- Azure DevOps threads in the same thread list, diff rows and feedback payload as BranchView threads, with a `source` that tells them apart.
- No Azure DevOps call on the 2 second head poll.
- Every failure ends in a review that still works, with a notice that says what to do.

**Non-Goals**

- Writing anything to Azure DevOps: no replies, no status changes, no votes.
- GitHub or other hosts.
- Pull request iterations other than the latest, and comparing iterations.
- Showing pull request reviewers, votes, policies or builds.

## Decisions

### Running az

One `AzRunner` on CliWrap, used for every call:

- Resolve the executable once per process. On Windows, find `az.cmd` on `PATH`; if `..\python.exe` exists next to its folder, run `python.exe -X utf8 -IBm azure.cli <args>` directly. This gives UTF-8 output and avoids `cmd.exe` re-parsing the arguments (branch names may contain `&` or `%`). If the layout is different, run `az.cmd` and accept lossy output. On macOS and Linux, run `az` from `PATH`.
- Arguments are passed as an argument list, never as one string. Every call adds `--output json --only-show-errors`.
- Environment: `AZURE_CORE_NO_COLOR=1`, `AZURE_CORE_COLLECT_TELEMETRY=false`, `AZURE_CORE_SURVEY_MESSAGE=false`, `AZURE_EXTENSION_USE_DYNAMIC_INSTALL=no`. Without the last one, az offers to install a missing extension and crashes with `EOFError` because no input is available.
- Timeout 30 seconds per call. Output read as UTF-8 and parsed with `System.Text.Json`.
- Errors are classified from the exit code and stderr:

| Condition | State |
| --- | --- |
| executable not found | `az-missing` |
| stderr contains `az extension add` or `is misspelled or not recognized by the system` | `extension-missing` |
| stderr contains `az login`, `az devops login`, `TF400813` or `401` as a standalone number (so `TF401019`, repo not found, is not matched) | `not-logged-in` |
| timeout | `error` with "Azure DevOps did not answer within 30 seconds." |
| anything else | `error` with the first line of stderr |

An `az` call never writes to our stdout: CliWrap captures both streams, which keeps MCP mode safe.

Alternative considered: the Azure DevOps .NET client or REST with a token from `az account get-access-token`. Rejected by the project rule that Azure DevOps is read through the `az` CLI only.

### Detecting Azure DevOps

`git remote get-url origin`, then match (case-insensitive host, URL-decoded path segments):

| Form | Example |
| --- | --- |
| `https://[user@]dev.azure.com/{org}/{project}/_git/{repo}` | `https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection` |
| `https://{org}.visualstudio.com/[DefaultCollection/]{project}/_git/{repo}` | `https://contoso.visualstudio.com/Project/_git/Repo` |
| `git@ssh.dev.azure.com:v3/{org}/{project}/{repo}` | |
| `{org}@vs-ssh.visualstudio.com:v3/{org}/{project}/{repo}` | |

The result is `{ organizationUrl: "https://dev.azure.com/{org}", project, repository }`. A trailing `.git` is removed from the repo name. No match (or no `origin`) gives state `not-azure-devops` and no `az` call is made.

### The az commands

With `O` = organisation URL, `P` = project, `R` = repository name:

1. Pull request:

   ```
   az repos pr list --organization O --project P --repository R --source-branch <branch> --status active --top 10 --output json --only-show-errors
   ```

   Pick the item with the latest `creationDate`. None gives state `no-pull-request`. Kept fields: `pullRequestId`, `title`, `isDraft`, `sourceRefName`, `targetRefName`, `createdBy.displayName`. The web address is `O/{P url-encoded}/_git/{R url-encoded}/pullrequest/{id}`.

2. Latest iteration:

   ```
   az devops invoke --organization O --area git --resource pullRequestIterations --route-parameters project=P repositoryId=R pullRequestId=<id> --http-method GET --api-version 7.1 --output json --only-show-errors
   ```

   Take the item in `value` with the highest `id`. Kept: `id`, `sourceRefCommit.commitId`, `commonRefCommit.commitId`.

3. Threads, tracked to that iteration:

   ```
   az devops invoke --organization O --area git --resource pullRequestThreads --route-parameters project=P repositoryId=R pullRequestId=<id> --query-parameters $iteration=<latest id> $baseIteration=0 --http-method GET --api-version 7.1 --output json --only-show-errors
   ```

   `$iteration=<n>` is one argument passed literally; no shell is involved, so `$` needs no escaping.

The three calls run in sequence. Step 1 runs inside `open_review` so its result can carry the pull request link; steps 2 and 3 run in the background and end with SSE events.

### Parsing threads

For each item in `value`:

1. Drop it when `isDeleted` is true.
2. Keep only comments with `commentType == "text"` and `isDeleted != true`. Drop the thread when none are left. This removes vote, push, reviewer and status entries, which are `system` comments, whatever their `properties` say.
3. Status: map `active` to `active`, `fixed` to `fixed`, `wontFix` to `wontFix`, `closed` to `closed`, `byDesign` to `byDesign`, `pending` to `pending`, anything else (including missing) to `unknown`. The page labels them Active, Fixed, Won't fix, Closed, By design, Pending, Unknown.
4. Position, from `threadContext`:
   - `null` or no `filePath`: an Overview thread (`file: null`).
   - The thread's iteration is the tracked iteration (`trackingCriteria`) when present, else the iteration it was written on (`pullRequestThreadContext.iterationContext.secondComparingIteration`), else the latest iteration.
   - `rightFileStart` present: side `head`, lines `rightFileStart.line` to `rightFileEnd.line` (end defaults to start), placed on the `sourceRefCommit` of the thread's iteration.
   - else `leftFileStart` present: side `base`, lines `leftFileStart.line` to `leftFileEnd.line`, placed on the `commonRefCommit` of the thread's iteration (or the earlier iteration's `sourceRefCommit` for an iteration-to-iteration comparison).
   - `filePath` without either: a file-level thread, shown at the top of that file's diff and in the Overview panel.
   - The leading `/` is removed from `filePath`. Offsets are ignored; comments are on whole lines.
5. Comments in `publishedDate` order with `id`, `author.displayName`, `content`, `publishedDate` and the bot flag.

Bot rule: a comment is from a bot when `author.descriptor` starts with `svc.` or `s2s.` (service and service-to-service identities), or `author.uniqueName` is empty, or `author.displayName` ends with `[bot]` or contains `Build Service`. A thread is shown with a bot badge on each bot comment, not on the thread.

### Placing threads on local code

Each parsed thread with a file gets a synthetic anchor `{ commit, file, startLine, endLine }` on the commit from step 4. Then the re-anchoring steps from `add-agent-review-loop` run with old commit = that commit and new commit = the local head (side `head`) or the local merge base (side `base`). When the commits are equal, the thread is placed as reported.

If the old commit is missing locally (`git cat-file -e <sha>^{commit}` fails), run `git fetch --no-tags origin <branch>` once per fetch cycle (20 second timeout, the same non-interactive git environment), then check again. This only updates `refs/remotes/origin/<branch>`. If the commit is still missing, every Azure DevOps thread on that side is outdated.

An outdated Azure DevOps thread keeps the reported file and lines as its anchor, has `anchor.code` read from the old commit when it exists (otherwise `null`), and is listed in the Overview panel as well as above its file's diff.

Local commits re-run the placement from the cached parsed threads; Azure DevOps is not called.

### Cache and refresh

Per open review, in memory only:

```
AdoSnapshot { state, message, fetchedAt, pullRequest, iteration { id, sourceCommit, commonCommit }, threads[] }
```

- Fetch on `open_review` and `branchview open`, on `refresh_review`, and on `POST /api/reviews/{id}/azure-devops/refresh`. A fetch already running for the review is joined, not repeated.
- The head poll never calls `az`. A head move re-places cached threads.
- A failed fetch keeps the previous `pullRequest` and `threads` and only updates `state`, `message` and `fetchedAt`.
- `refresh_review` waits for the fetch (up to the `az` timeouts) so its result reflects Azure DevOps; `open_review` waits for step 1 only.

Azure DevOps thread content is not written to the state file; it is always refetched. What the developer and the agent add to an Azure DevOps thread is.

### State file additions

The file stays at version 2. Every thread already has a `source` field; this change adds entries with `source: "azure-devops"` to the existing `threads` list to hold local data for Azure DevOps threads:

```json
{
  "id": "ado_1015017",
  "source": "azure-devops",
  "adoThreadId": 1015017,
  "resolved": false,
  "comments": [ { "id": "c_8e21aa03bc", "author": "developer", "body": "Agent, please do this", "state": "draft", "commit": "47be001c...", "batchId": null, "createdAt": "...", "updatedAt": "..." } ]
}
```

These entries hold only BranchView comments and the local resolved flag. Position and Azure DevOps comments come from the snapshot when the thread list is built. When a fetch no longer returns a thread that has local comments, the thread is shown from its local entry alone, outdated, in the Overview panel, with the notice "No longer in the pull request".

### HTTP contract additions

`GET /api/reviews/{id}` gains:

```json
{
  "pullRequest": {
    "id": 111709,
    "title": "Cleanup: Remove the Application project and call Result extensions as extensions",
    "url": "https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection/pullrequest/111709",
    "isDraft": false,
    "iteration": 3,
    "sourceCommit": "640c063a923937c0a19f83efb9ea123d8222deaf",
    "matchesHead": false
  },
  "azureDevOps": {
    "state": "ok",
    "message": null,
    "fetchedAt": "2026-10-15T10:00:05Z",
    "loading": false
  }
}
```

`azureDevOps.state` is one of `ok`, `not-azure-devops`, `az-missing`, `extension-missing`, `not-logged-in`, `no-pull-request`, `error`. `pullRequest` is `null` unless a pull request was found. `matchesHead` is true when the iteration's source commit equals the local head.

`GET /api/reviews/{id}/threads` returns Azure DevOps threads in the same list:

```json
{
  "id": "ado_1015017",
  "source": "azure-devops",
  "adoThreadId": 1015017,
  "adoStatus": "fixed",
  "url": "https://dev.azure.com/contoso/.../pullrequest/110096?discussionId=1015017",
  "file": "src/LaunchOfferV3Builder.cs",
  "side": "head",
  "startLine": 116,
  "endLine": 116,
  "anchor": { "commit": "0aaf061...", "file": "src/LaunchOfferV3Builder.cs", "startLine": 116, "endLine": 116, "code": "..." },
  "outdated": false,
  "overview": false,
  "resolved": false,
  "comments": [
    { "id": "ado_1015017_1", "author": { "kind": "azure-devops", "name": "Alex Reviewer", "isBot": false }, "body": "...", "state": "published", "createdAt": "2026-10-12T14:15:14.67Z" },
    { "id": "c_8e21aa03bc", "author": { "kind": "developer", "name": "You" }, "body": "Agent, please do this", "state": "draft", "createdAt": "..." }
  ]
}
```

- `overview` is true for threads without a file, file-level threads and outdated Azure DevOps threads. BranchView threads always have `overview: false`.
- Comment `state` `published` is only used for Azure DevOps comments; they cannot be edited, deleted or sent.
- `adoStatus` and `adoThreadId` are `null` on BranchView threads.

The existing write routes accept Azure DevOps thread ids:

- `POST /api/reviews/{id}/threads/{threadId}/comments` creates the local entry on first use and adds a developer draft.
- `PUT /api/reviews/{id}/threads/{threadId}/resolved` sets the local resolved flag only. It is allowed even though the thread has no sent BranchView comment.
- `PATCH` and `DELETE` on an `ado_..._n` comment id return 409 `{ "error": "not-a-draft" }`.

New route: `POST /api/reviews/{id}/azure-devops/refresh` starts a fetch and returns 202 `{ "loading": true }`.

New SSE event: `azure-devops-updated` with `{ "reviewId": "...", "state": "ok" }`, sent when a fetch starts (`loading`) and ends. A fetch that changes threads also sends `threads-updated` with reason `azure-devops`.

### MCP additions

- `open_review`: `pullRequest` is `{ "id": 111709, "title": "...", "url": "..." }` or `null`. A new field `azureDevOps` carries the same `state` and `message` as the HTTP field so the agent can tell the developer to run `az login`.
- `refresh_review`: new fields `pullRequest` and `azureDevOps`, as above, after the fetch.
- `reply_to_comment` accepts `ado_<id>` thread ids. The reply is stored locally with author `agent` and is never sent to Azure DevOps.
- `get_review_status`: counts include Azure DevOps threads; new field `azureDevOpsThreads` (count).
- Feedback comments on Azure DevOps threads use the thread's current placement (or anchor when outdated) and `replyTo: { "source": "azure-devops", "author": "Alex Reviewer", "body": "..." }` taken from the comment just before the reply. For an Overview thread without a file, `file`, `side`, `lines`, `commit` and `code` are `null`. A new field `threadUrl` on every feedback comment holds the Azure DevOps discussion address for Azure DevOps threads and `null` otherwise.

### Page

- Header: "PR 111709" link with the title as tooltip, a draft label when `isDraft`, a refresh button with a spinner while `loading`, and "Updated 2 min ago" from `fetchedAt`.
- Notice row under the header for `az-missing` ("Install the Azure CLI to see pull request comments"), `extension-missing` ("Run az extension add --name azure-devops"), `not-logged-in` ("Run az login to see pull request comments"), `no-pull-request` ("No active pull request for this branch") and `error` (the message). It can be dismissed for the session. Nothing is shown for `not-azure-devops` or `ok`.
- Overview panel: an "Overview (N)" entry above the file tree; selecting it shows the overview threads in the file pane, each with its file and lines when it has them, linking to the file.
- Thread rows show an "Azure DevOps" badge, the status label, and a link to the discussion in Azure DevOps. Threads with status `fixed`, `wontFix`, `closed` or `byDesign`, and threads resolved locally, start folded.

## Risks / Trade-offs

- [The `az` CLI is slow to start (1 to 3 seconds per call)] → three calls per fetch, run in the background except the pull request lookup; never on the poll.
- [Azure DevOps positions are reported for the latest iteration, and the local branch may be behind it (not pulled)] → the same placement runs from the iteration commit to the local head; lines that changed between them are outdated, which is correct because the local code differs.
- [The bot rule misses a bot that posts with a person's account] → it only affects a badge.
- [`az.cmd` layouts other than the MSI install lose non-cp1252 characters] → fallback is still readable; the doctor command in `add-review-polish` reports which runner is used.
- [Large pull requests with hundreds of threads] → one call returns all threads; parsing and placement are linear.

## Open Questions

- Whether file-level threads (a file path with no lines) occur often enough to need their own place in the diff. They are shown at the top of the file and in the Overview panel for now; this can change without touching the spec.
