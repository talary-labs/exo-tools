# Exo hand-off for Claude Code

This brief carries the design work from a Claude chat into a Claude Code session.
Read it first, then the three design docs in this folder.

## Files in `docs/exo/`

| File | What it holds |
| --- | --- |
| `exo-handoff.md` | This brief: decisions, order of work, open questions |
| `exo-vision-and-platform.md` | Vision, ethos, naming, process model, shared packages, MCP core and domain tools, contexts, Session tab, Conversation tab, thread button |
| `exorelease-design.md` | ExoRelease: what it tracks, stage states, covered failures, watches and follow-ups, release map, status banner, Azure DevOps calls, safety |
| `exoinsights-design.md` | ExoInsights: findings, evidence, data flow, sample rows, pairing with the investigation and stream reading skills and the service MCPs |

Mockups (reference only, not code): ExoRelease pipeline map, and ExoInsights investigation page. See `mockups/` if screenshots were added.

## The idea in one paragraph

Exo is a suite of local web tools that run beside a Claude Code session. The terminal chat stays at the centre. Each tool shows the work for one job, so the engineer and the agent see the same thing. Either one can start a thread on anything in the view. A thread can continue on the page or in the chat. It remains one conversation.

## Decisions already made

### Suite and names
- Suite name: **Exo**. Category: agent engineering environment.
- Tools: **ExoBranch** (was BranchView), **ExoRelease**, **ExoInsights**, **ExoMessageBus**.
- Commands: `/exo branch`, `/exo release`, `/exo insights`, `/exo bus`. `/exo` alone lists open tools.
- Two other naming patterns are liked and may replace these before implementation. See the Naming section of the vision doc. Do not rename code until this is settled.
- Placeholder package name: `Talary.Exo`.

### Architecture
- **One tool, one process.** Each tool has its own MCP server (stdio), web API and React app, like BranchView today.
- **Shared .NET library** taken out of BranchView: MCP stdio server, local web server on 127.0.0.1 with a random port, session token and `Host` checks, SSE, the blocking wait call, state save and resume, the Azure DevOps GET client with `az` sign-in.
- **Shared npm package**: SSE hook, token handling, layout, Conversation tab, thread button, thread view, Session tab, theme picker, icons.
- Both packages live in BranchView's repo and publish through the existing feed and pipeline.
- **No single host or proxy for now.** Each tool keeps its own port.
- **MCP tools in two layers.** Core tools in the library (open session, wait for feedback, reply in thread, set item status, get selection, close session). Domain tools per tool, added with `WithTools<T>()`.

### Conversation and threads
- **Thread button** on every anchorable object, always at the top left. Same in every tool. Shows state: none, count, unread, waiting for agent.
- **Active threads are expanded inline,** directly under their anchor. No thread rail.
- **Conversation tab** lists all threads. Each carries a snapshot of its anchor, so it reads on its own. Replies on the page or in the tab go to the same thread.
- **Delivery state is shown honestly:** "waiting for the agent" or "agent has it".
- **The terminal is the session chat.** There is no chat panel inside the tools.

### Contexts
- One session can hold several contexts: repos (ExoBranch, ExoRelease), cases (ExoInsights), namespaces per environment (ExoMessageBus).
- Every thread belongs to one context, set at creation.
- Every message to the agent starts with a fixed context header, including the local path.
- Replies go by thread ID. Feedback from the wait call is grouped by context. The tool refuses actions outside the thread's context.
- **Shared Session tab,** first in the tab bar, filled by each tool. Grouped by context, one column, needs-you first. Each tool maps its states to four levels: needs you, waiting, in progress, done.

### ExoRelease
- Primary use: track this change until it is released, and act on what happens.
- Lists pipelines by repo, not by name: `_apis/build/definitions?repositoryId=<id>&repositoryType=TfsGit`.
- Tracks a change across all the pipelines it triggered, including the PR pipeline.
- **Covered failure:** a failed run is covered when a later passing run contains the commit (`git merge-base --is-ancestor`). Covered is grey, not red.
- **Red means "needs you".**
- **Watches** hold follow-ups per outcome. The agent proposes them, the human confirms. Actions that change things always need a human confirm. The agent never approves a deployment.
- **Status banner** at the top of the watch view, in plain words, coloured by state.
- **Release map:** one row per pipeline, environment bands, parallel stages split and join. Use pipeline words only: pipeline, run, stage, environment. Never tube words.
- **Colours:** environments are one blue, darker toward Prod. Passed stages and the solid connector are green. Stages not run yet are joined by a dashed line.
- **Views:** Session (all repos), Pipelines (repo overview and watch map), Conversation.

### ExoInsights
- Pairs with the developer's investigation skill, a stream reading skill and the service MCPs the developer has connected.
- **Finding** = one statement with proof. Status: open, confirmed, rejected, inconclusive. Only the human confirms.
- **Evidence strength:** claim (log only), confirmed (in the stream), service-computed (`get_state` summary, quoted as returned).
- **ExoInsights runs KQL itself** (Log Analytics, App Insights, ADX) with the engineer's `az` sign-in. The agent runs service MCP calls. Long streams go to a dump file that ExoInsights loads.
- Route per service comes from each MCP's `service-info`, with a fallback.
- Small results go to the agent in full. Large results go as a summary plus chosen sample rows. The agent can override the limit, or read the saved file.
- **Layout:** a tree on the left (Overview, Cases, Timeline, Findings, Evidence, Account state), one content column, inline threads.
- **Cases** carry linked IDs with copy buttons. A new case starts from a thread: paste one ID, and the agent finds the rest.
- Fixed tabs: Investigation, Report, Conversation, and a **Finish investigation** button.

### Skill changes
- The investigation skill stays the source of method. Add a small "When ExoInsights is running" section. Keep the plain terminal path working.
- The skill needs an ADX route anyway, driven by `service-info`.

### Look and feel
- Match ExoBranch: GitHub Light style, the theme picker, and its icon set.
- Green for finish and confirm, blue for send, purple for the agent's name.
- Icons on tabs and buttons.

## Suggested order of work

1. **Extract the shared platform from BranchView.** Move the server parts into the .NET library and the UI parts into the npm package. BranchView keeps working, unchanged for its users.
2. **ExoRelease, first version.** One repo, read-only Azure DevOps, the repo overview, the watch map with the status banner, covered failures, the Conversation tab, threads on stages.
3. **Watches and follow-ups,** with human confirm for anything that changes state.
4. **Contexts and the Session tab,** first in ExoRelease, then in BranchView.
5. **ExoInsights,** starting with KQL evidence, findings and the case tree.
6. **Skill updates:** the ExoInsights section and the ADX route.

## Open questions

- Final naming pattern: current names, verb first, or role names.
- ExoBranch's theme tokens and icon set: confirm the source files to share.
- ExoRelease: what counts as "released" (production only, or each environment); notifications outside the terminal; pipelines in other repos that deploy the same change.
- ExoInsights: where the service-to-store map comes from; report export format; how redaction works.

## First prompt for the Claude Code session

> Read `docs/exo/exo-handoff.md` and the three design docs it lists. Then look at the BranchView source. Propose a plan for step 1, extracting the shared platform, as a list of projects, files and moves. Do not write code until I agree the plan.
