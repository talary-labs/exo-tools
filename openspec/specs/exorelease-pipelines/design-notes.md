# exorelease-pipelines: design notes

- Pipelines by repo: `_apis/build/definitions?repositoryId=<id>&repositoryType=TfsGit`. The repo id and default branch
  come from `_apis/git/repositories/<name>`, read once per repo.
- Runs: `_apis/build/builds?definitions=<ids>&maxBuildsPerDefinition=6&queryOrder=queueTimeDescending`. Completed
  timelines are cached for the life of the process; definitions for 10 minutes.
- Refresh: every 30 seconds for repos with an open watch, every 2 minutes otherwise.
- Kind from the pipeline name: "pr validation", "- PR", "-pr" give PR validation; "infra" gives Infra; "nightly" or
  "scheduled" give Scheduled; else CI/CD.
- `ReleasePoller` ticks every 30 seconds but reads only when `ReleaseSession.Claimed` (set by `open_release` or `exorelease open`); an ExoRelease another Claude session started stays idle. After each read the cache of completed runs' timelines keeps only the runs that read returned.
