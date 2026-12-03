# exorelease-watch: design notes

Code: `src/ExoRelease/Release`, `src/ExoRelease.Web/src/watch`.

- Runs carrying the change: `git merge-base --is-ancestor <change> <run commit>`. A missing commit starts one
  `git fetch --quiet --no-tags origin`, at most every 5 minutes per repo; answers are cached.
- PR validation runs are matched by `triggerInfo["pr.number"]`. Scheduled runs (`reason == "schedule"`) are left out.
- Stage records come from `_apis/build/builds/<id>/timeline` (`type == "Stage"`). Waiting for approval is a
  `Checkpoint` child with a `Checkpoint.Approval` child `inProgress`. Approvers come from
  `_apis/pipelines/approvals?state=pending&$expand=steps` (`pipeline.owner.id` is the run id).
- Parallel stages: started within 60 seconds of the stage before, which had not finished.
- Environment from words in the stage identifier (split at capitals) and name: stg, staging, uat, preprod, pre prod
  give Staging; prd, prod, production, live give Prod; dev, development give Dev. Large when the words include
  deploy, deployment, release or rollout.
- Stuck: running longer than 3 times the median length of the stage in recent passed runs, and at least 15 minutes;
  one hour when there is no history.
- Run numbers drop the pipeline name some pipelines put in front.
- Map layout: one CSS grid, columns are the label plus the bands present; a stage with no environment stays in the
  band of the environment before it.
- A watch started from a commit finds its pull request in the merge message (`WatchAnalysis.PullRequestOf`: "Merge pull
  request N ..." or "Merged PR N: ..."); new watches store it, older ones read it on each view.
- A validation run's stages lose their environment on the map, so plan stages such as "Production What-If" stay before
  "Merged" and never count as a release.
- `StatusBanner.State` is the stage state whose large icon the banner shows; the page no longer draws its environment
  chips (the Session tab still does).
- Pipeline names drop the repo's name in front (`WatchAnalysis.ShortName`), on map rows and overview rows.
- Bands mix `--env-stg` at 5%, 9% and 14% for Dev, Staging and Prod. Passed stages have no ring; a large stage that has
  not run is outlined in its environment's blue; the selected stage is marked by a bold, underlined name.
- The key is a `Dialog` ("Map key") opened by the Key button in the map heading.
- A watch of an active pull request has an empty `Commit` and `PullRequestStatus = active`. Each refresh reads the pull
  request (`_apis/git/repositories/<repo>/pullrequests/<id>`): on `completed` its `lastMergeCommit` becomes the commit,
  on `abandoned` the watch is marked and tells the agent nothing more. `lastMergeCommit` of an active pull request is
  the trial merge, so it is never used before completion.
- A commit whose message names a pull request is stored as that pull request (title read from Azure DevOps when it
  answers), and a second watch of the same pull request or merge commit returns the first.
- `WatchView.Rows` still holds the later runs (`Later: true`) for the banner, covered failures and notices; each own
  row lists them in `AlsoIn` (build number, link, status line). The page and `get_watch_status` show only own rows,
  with "Also in".
- Page: tabs Session, Change (default; `?watch=` else the repo's first watch, written to the address with
  `replaceState`), Repo pipelines (`?tab=pipelines`), Conversation. The Change tab's aside lists
  `RepoContextView.Watches` and posts `{ pullRequestId }` to `/api/repos/<id>/watches`.
- Triggered runs: while a repo has a merged, live watch, each refresh reads the project's runs with
  `reasonFilter=resourceTrigger` queued since the oldest run read (`$top=100`). A run's `triggerInfo.pipelineId`, with
  `artifactType` `Pipeline`, is the run that started it (`PipelineRun.TriggeredByRunId`). The runs reached from the
  repo's runs are kept in `RepoSnapshot.Triggered` with their timelines; a watch adds those reached from its carrying
  runs, one lane per pipeline. They are not checked with git, since their commit is in another repo.
- The header's drop-down entries are `<repoId>/<watchId>` per live watch, grouped by repo name, or `<repoId>` for a
  repo with no live watch. `SessionView` leaves out a repo with no live watch unless the agent opened it in this process.
- Repos are found by their Azure DevOps web address as well as their id, so a second worktree reuses the first record
  and moves `Root` to itself.
- The triggered read starts at the first run of a watched merge commit (else the oldest run read) and is limited to the
  repo's project; a trigger from another project is not followed. A read that returns all 100 runs is logged, since
  older triggered runs may be missing. The read code is `RepoReader`; `ReleaseSession` keeps the saved state.
- A second clone of the same remote also reuses the record. Git reads then use the clone opened last, which may lack a
  commit fetched only in the first; the ancestry check fetches before it gives up.
