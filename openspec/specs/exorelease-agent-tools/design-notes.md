# exorelease-agent-tools: design notes

- `ReleaseTools` and `CoreTools` are registered with `WithTools<T>()`; server name `exorelease`; instructions from
  `AgentSkill.LoopSummary`. The full skill is `plugins/exo/skills/release/SKILL.md`, embedded in the package.
- `exorelease watch` reads the claim file for the port and token and long-polls `GET /api/feedback/pending?waitSec=60`.
  Exit codes: 0 found, 2 not running.
- Page address: `/release?token=…&repo=<repo id>&watch=<watch id>`. Repo ids are the first 12 hex characters of the
  SHA-1 of the lower-cased repo root.
- `open_release` returns `pipelineCount`, not each pipeline; `watch_change` takes `pullRequestId` (active or completed) before `commit`; `get_watch_status` rows are lanes with `alsoIn` lines and carry `pullRequestId` and `pullRequestStatus`.
