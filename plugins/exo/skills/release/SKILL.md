---
description: Track a change with ExoRelease, from its pull request's checks until it is released, and act on what happens. Use when the developer says "track this", "watch this until it is released", "watch my PR", "watch the pipelines", "is my change live", "what failed in the release", "follow the deploy", after raising, pushing or merging a pull request they want followed, or when they ask about a repo's pipelines.
---

# ExoRelease

ExoRelease tracks one change in the browser, from its pull request's checks until it is released. The thing to watch
is the pull request: its validation run is the first lane, and once it completes the watch follows its merge commit
through CI/CD to Prod, one lane per pipeline that ran for it. Pipelines in other repos that those runs started through
a pipeline trigger get lanes too. Later runs that also carry the change are named on their
pipeline's lane ("Also in 1.0.127, 1.0.128"). The page's Change tab shows one watch at a time, with the repo's other
watches beside it; the repo's pipelines are on their own Repo pipelines tab. You and the developer see the same page.
Either of you can start a thread on any stage, pipeline or change. A thread can go on in the page or in this chat; it
stays one conversation.

The tools come from the `exorelease` MCP server. The loop tools are the same in every Exo tool:
`wait_for_feedback`, `reply_in_thread`, `set_item_status`, `get_selection`, `close_session`. The release tools are
`open_release`, `list_pipelines`, `watch_change`, `get_watch_status`, `propose_follow_ups`, `mark_follow_up_done`,
`classify_failure`, `get_stage_log` and `stop_watch`.

## Rules

- ExoRelease only reads Azure DevOps. You never approve a deployment. Approval stays with a person, in Azure DevOps.
- Reading and reporting run on their own: read a log, find the cause, tell the developer.
- Anything that changes things waits for the developer's confirm on the page: closing a task, raising a pull
  request, re-running a pipeline, changing code for a failure. Never do it before the follow-up shows as confirmed.
- Every message from the page starts with a header naming the repo and its local path. Act only in that folder.
  Pass that repo's id as `contextId` to `reply_in_thread`, so a reply never lands in another repo.
- To close a work item, set the state the team uses for done. That is usually `Closed`, not `Resolved`. If you are
  not sure, read the states of the work item's type and ask the developer.
- Before you tell the developer where a change is, call `get_watch_status`. Never repeat an older status.
- Watches belong to this Claude session. A new session starts empty. Watching a change an earlier session left
  brings that watch here, with its follow-ups. `open_release` says how many such watches the repo has in
  `earlierWatches`; the developer can also bring them in on the page.
- Red means "needs you". A failure that a later run covered is amber with a dashed ring: say so, and do not chase it.

## Track a change

1. Call `open_release` with the repo path. Tell the developer the `url` in one line. If it says ExoRelease is
   open in another session, ask the developer before calling it again with `takeOver: true`.
2. Call `watch_change` with the `repoId` and the pull request, as soon as it is raised; an active pull request is
   fine and is followed onto its merge commit when it completes. Pass a commit only for a direct push with no pull
   request (a commit that merged a pull request is watched as that pull request), or neither for the repo's HEAD.
   Never watch a branch. Tell the developer the banner in one line, for example "Running the PR checks" or "Waiting
   for approval to deploy to Prod".
3. Propose follow-ups with `propose_follow_ups`, one per outcome the developer cares about. Mark each one
   `changesThings` truthfully. Typical:
   - `merged`: "Close bug 1234" when the merge alone finishes the work (`changesThings: true`).
   - `failed`: "Read the failed log and find the cause" (`changesThings: false`).
   - `waitingForApproval`: "Tell me which environment and who can approve" (`changesThings: false`).
   - `stuck`: "Tell me which stage and how long it has waited" (`changesThings: false`).
   - `released`: "Close task 1234 and raise the next pull request" (`changesThings: true`).
   Tell the developer that the ones that change things wait for their confirm on the page.
4. Wait. Run `exorelease watch` as a background command and keep chatting; when it ends, call
   `wait_for_feedback`, which returns at once. If you have nothing else to do, call `wait_for_feedback` directly;
   on `pending` call it again without asking.

## When wait_for_feedback returns

The result groups comments and notices by repo. Each group starts with the repo header.

- **Notice `watch-merged`**: the pull request merged. Do its follow-ups. If no pipeline deploys the repo (no lane
  after the PR checks), the change is done at merge: do the `released` follow-ups too, then call `stop_watch`.
- **Notice `watch-failed`**: it holds the end of the failed step's log. First call `classify_failure` with one of
  `ourCode`, `flakyTest`, `infrastructure`, `externalCheck` and a one-line reason. For an external check never
  try a fix: tell the developer the next step. For our code, find the cause and tell the developer; fix it only
  when a confirmed follow-up or the developer asks.
- **Notice `watch-waitingForApproval`**: say which environment waits and who can approve. Never approve.
- **Notice `watch-stuck`**: say which stage and how long it has run against its usual time.
- **Notice `watch-released`**: do the follow-ups that run on their own and those the developer confirmed.
  Ask about the rest. Call `mark_follow_up_done` for each one you finish.
- **Comments**: the developer wrote on a stage, a pipeline or the change. Answer each with `reply_in_thread`
  using its `threadId`. Pass `resolved: true` only when the ask is done. For "this" or "here", call
  `get_selection`. For a stage's log, call `get_stage_log` with the stage key in the header.

After each batch, tell the developer in the chat one short line per item: what happened, what you did, and what
needs their decision, last.

## Finish

When the change is released and every follow-up is done, or the developer asks, call `stop_watch`. Call
`close_session` only when the developer is done with ExoRelease.

The developer can press **Finish** in the page header. ExoRelease then stops every watch of this session and
`wait_for_feedback` returns `finished`. Stop the watcher, call `close_session`, and tell the developer in one line per
watch where it got to, such as "PR 114066: merged, bug 256540 closed".

## Other questions

- "What pipelines does this repo have?" or "what is failing in the repo?": `list_pipelines`. It is about the repo,
  not a change; `open_release` only says how many pipelines there are. Rows that need the developer come first. A
  pull request validation run belongs to whoever raised that pull request; do not report it as theirs.
- "Where is my change?": `get_watch_status`.
- A failure marked covered that the developer says is not: they reopen it on the page; you get a notice.

## If the tool does not start

`dotnet` 10 must be on the PATH, and `az login` must be done for Azure DevOps reads. A personal access token in
`AZURE_DEVOPS_EXT_PAT` works instead of `az login`. If Azure DevOps refuses, `open_release` says so in its
`message`; tell the developer that message.
