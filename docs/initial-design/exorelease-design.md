# ExoRelease: Design

Oct 22, 2026 · Marc Talary. Exported from the Claude doc https://claude.ai/artifact/KS6zFZz4gZe4rMCP9Tf7tC on 2026-10-26.

## Purpose

The primary use case is: track this change until it is released, and act on what happens.

Today, Azure DevOps does not show pipelines under their repo. You search by name and scan long lists. Watched
pipelines get lost. This causes missed failed deployments and missed follow-ups, like the next pull request or closing
tasks.

ExoRelease is a local web page beside a Claude Code session. It uses the same pattern as ExoBranch: an MCP server, a
local web server, and shared context between the chat and the page.

The server parts, the core MCP tools and the conversation tab come from the shared platform. See Exo: Vision and
Platform.

## What it tracks

The tool tracks a change, not a pipeline. A change is a commit or a merged pull request.

- Start the tool inside a repo. It finds the repo from `origin`.
- It lists only the pipelines for that repo. No folder names or naming convention needed.
- It finds every run the change triggered, across all those pipelines.
- The page shows one row per pipeline and one cell per stage or environment.

You can track several changes at once. Each one shows as its own card.

## Run states

Each stage cell shows one state.

| State | Meaning |
| --- | --- |
| Passed | The stage finished with success |
| Failed | The stage finished with an error |
| Covered | It failed, but a later run released the same commit and passed |
| In progress | The stage is running |
| Waiting for approval | The stage needs a person to approve |
| Stuck | Queued or running much longer than usual for this stage |

**Covered failures.** The tool checks with git: `git merge-base --is-ancestor <commit> <later run commit>`. If this is
true and the later run passed, the failure is covered. You only chase real failures.

**Stuck.** The tool compares the time against recent runs of the same stage.

**Classify each failure.** Before the agent tries a fix, it sorts the failure: our code, a flaky test,
infrastructure, or an external check. For an external check, the agent never tries a fix. It tells you the next step.
The idea comes from the [mParticle ci-watcher skill](https://openskillindex.com/skills/mparticle-aquarium-ci-watcher).

## Watches and follow-ups

You say "track this" in the chat. The agent creates a watch: the change, plus one follow-up per outcome. The agent
proposes the follow-ups. You confirm or edit them on the page.

| Outcome | Example follow-up |
| --- | --- |
| Failed | Read the failed step log and find the cause |
| Passed to production | Close task 1234 and raise the next pull request |
| Waiting for approval | Tell me which environment and who can approve |
| Stuck | Tell me which stage and how long it has waited |

**How it runs.**

1. The agent watches all runs for the change in the background.
2. When a cell changes state, the wait returns the event and its follow-up.
3. The agent does the follow-up and reports in the chat.
4. You click any cell to send its log to the agent as context.

**Why the tool holds the watch, not the chat.** Long sessions compact old context, so a plan said in the chat can be
lost. A deploy can outlast the session. The tool saves open watches, so a new session carries on.

**Send the log with the event.** When a stage fails, the wait returns the tail of the failed step's log too. The agent
does not need a second call. The idea comes from [ci-watch-mcp](https://glama.ai/mcp/servers/Faneraiy14/ci-watch-mcp).

**Standard follow-ups as MCP Prompts.** Common follow-ups, like "find the cause of this failure", ship as MCP Prompts.
The agent proposes them for each watch.

**Open on push.** A Claude Code hook opens ExoRelease after a push or a pull request merge, with the change already
tracked.

## The release map

The mockups are on the [ExoRelease pipeline map canvas](https://claude.ai/artifact/Lq2asWxB3ARsUAhun5Ge8S).

ExoRelease always starts from a repo. It has two views, beside the conversation tab from the shared platform.

| View | When | What it shows |
| --- | --- | --- |
| Repo overview | Home page for the repo | Every pipeline for the repo, one row each, with stages as ticked chips. Rows that need you come first |
| Watch map | When you watch a change | Every pipeline the change triggered, drawn as one map |

**The status banner:** the watch view opens with one large banner that says where the change is now, in plain words.
For example, "Waiting for approval to deploy to Prod" or "Released to Prod". It shows the change, one chip per
environment, how long the current state has lasted, and the one action that moves it on. Its colour follows the state:
amber for waiting, green for released, red for failed. Anything else that needs you, such as a failed infra pipeline,
shows as a red strip directly under the banner.

**The watch map:**

- Each pipeline is drawn as one row, with its stages in order.
- The PR validation pipeline is the first line. At "Merged" it joins a trunk, and the merge starts the other pipelines.
- Parallel stages split and join again, as in the pipeline definition.
- Dev, Staging and Prod sit in vertical bands. The same environment lines up across all pipelines. Dashed links join the same environment across pipelines.
- A solid grey line joins stages that have run. A dashed line joins stages still to run, so you see at once what has not run yet.
- A later run that contains the change joins the map as a new row, with a tint.
- You select a stage to talk about it. Its log can go to the agent as context.

**Stage sizes and colours:**

| Stage | Look |
| --- | --- |
| Environment (Dev, Staging, Prod) | Large. One blue, darker toward Prod: light blue Dev, mid blue Staging, deep navy Prod |
| Any other stage | Small. One colour for all |

**Stage states:**

| State | Look |
| --- | --- |
| Passed | Filled, white tick |
| Running | White, ring, spinner |
| Waiting for approval or stuck | White, pause icon, dashed halo, time pill |
| Not started or not run | White, light ring |
| Failed | Solid red, white cross |
| Failed, covered | White, environment ring, grey cross, grey dashed halo, grey pill naming the run that covered it |

**Red means "needs you".** A covered failure does not need you, so it is grey, not red. You can still reopen it if the
agent got it wrong.

## Azure DevOps calls

All calls are GET requests. Sign-in uses `az account get-access-token`, the same as ExoBranch.

| Need | Call |
| --- | --- |
| Pipelines for the repo | `_apis/build/definitions?repositoryId=<id>&repositoryType=TfsGit` |
| Runs for a branch | `_apis/build/builds?definitions=<ids>&branchName=<branch>` |
| Stage states of a run | `_apis/build/builds/<id>/timeline` |
| Waiting approvals | `_apis/pipelines/approvals?state=pending` |

The tool matches runs to the change by each run's source commit.

## Safety

- **The tool only reads.** It never writes to Azure DevOps.
- **Reading and reporting run on their own.** For example: read a log, find the cause, tell you.
- **Actions need your confirm.** Closing a task, raising a pull request or approving a stage always waits for you.
- **The agent never approves a deployment.** Approval stays with a person, in Azure DevOps.

## Open questions

- [ ] How does the agent act on follow-ups that change things? With an Azure DevOps write tool, or by drafting the action for you?
- [ ] What counts as "released": production only, or each environment?
- [ ] Should a watch notify you outside the terminal, for example a desktop notification?
- [ ] Do pipelines in other repos deploy this change too, for example shared infrastructure?
- [ ] Is the shared library with ExoBranch built first?
