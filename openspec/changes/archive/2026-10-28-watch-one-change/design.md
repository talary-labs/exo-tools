# Design

## Context

See proposal.md. Today `WatchRecord.Commit` is required, `ReleaseSession.WatchAsync` refuses a pull request with no
merge commit, `WatchAnalysis.RunsOfAsync` returns later runs as their own `MapRow`s (`Later: true`) and the page draws
each as a row. The Pipelines tab shows the overview table, the repo's watches above it, and a watch's map when one is
picked. `open_release` returns every pipeline.

## Goals / Non-Goals

**Goals:** a watch that follows a pull request from its validation run to its merge commit's release; one lane per
pipeline; the watch page as the default with a list of the repo's watches; a separate Repo pipelines tab.

**Non-Goals:** watching a branch; reading more runs per pipeline than today (six newest); changing follow-ups, notices
or the covered-failure rules.

## Decisions

### A watch can wait for its merge

`WatchRecord.Commit` becomes settable and may be empty while the pull request is active. `WatchRecord` gains
`PullRequestStatus` (`active`, `completed`, `abandoned`), saved with the state (no version change: an older file
reads as completed with its commit).

- `WatchAsync` with a pull request reads it. Completed: the commit is its merge commit. Active: no commit yet.
  Abandoned: refused with a plain message. The existing watch of the same pull request, or of its merge commit, is
  returned instead of a second one.
- `WatchAsync` with a commit sets the pull request from the merge message, as today, and matches an existing watch of
  that pull request.
- `RefreshAsync` reads each watched pull request still active (one GET each) and, on completion, sets the commit to the
  merge commit; on abandonment marks it and stops telling the agent.
- Azure DevOps' `lastMergeCommit` of an active pull request is the trial merge, not the change, so it is used only
  once the status is `completed`.

### Lanes, not rows

The server keeps every carrying run in `WatchView.Rows`, because the banner, the covered failures and the notices read
the later runs. Each own-run row gains `AlsoIn`: the later runs of its pipeline (build number, state word, link). The
page draws only rows with `Later: false` and shows `AlsoIn` as one line on the lane. The MCP `RowSummary` does the same:
later runs are folded into `alsoIn` on their pipeline's row.

### The banner before the merge

When the watch has no commit yet, `Banner` runs on the PR row only: a failure is red as today; a running stage gives
"Running the PR checks" (blue); otherwise "PR checks passed. Waiting for the pull request to complete" (amber,
waiting icon). An abandoned pull request gives "The pull request was abandoned" (done level, not-started icon), and
`TellAgentAsync` skips it.

### The page

Tabs: Session, Change (default), Repo pipelines, Conversation. The Change tab holds the watch page with an aside
listing the repo's watches (`RepoContextView.Watches`, already loaded for the Session tab) and a small form that
watches a pull request by number (`POST /repos/{repoId}/watches` with `pullRequestId`). The selected watch is
`?watch=`; without one the first watch of the repo is shown. The Repo pipelines tab is the overview table without the
watch summaries; Watch and Open map switch to the Change tab.

### Agent tools

`open_release` returns `pipelineCount` instead of `pipelines`. `watch_change`'s description says to pass the pull
request first, active or completed, and a commit only for a direct push. The skill says the same.

## Risks / Trade-offs

- [An active pull request's validation run is older than the six newest runs of its pipeline] → The lane is missing
  until the next run; the banner says the PR checks have not been seen yet ("Waiting for the PR checks").
- [Reading each active pull request on every refresh] → One small GET per active watch, only while it is active.
