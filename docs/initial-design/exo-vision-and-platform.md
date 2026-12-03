# Exo: Vision and Platform

Oct 22, 2026 · Marc Talary. Exported from the Claude doc https://claude.ai/artifact/PiCA5sCt5Mg5VXFPvNTUkC on 2026-10-26.

## Vision

The goal is Exo, an agent engineering environment: a set of visual tools that run beside a Claude Code chat. The chat
is at the centre. The tools extend it.

**The ethos:** tools are built around what the engineer is doing, not what they are looking at.

- A tool opens from a chat session.
- It shows the work, so the engineer and the agent see the same thing.
- They can discuss it on the view and in the chat interchangeably. It remains one conversation.

| The job | Not the artefact |
| --- | --- |
| Reviewing code | Navigating files in an IDE editor |
| Making sure a change is released, and the follow-ups are done | Checking a pipeline's status |
| Investigating and reporting on an issue | Reading logs |

**Principles:**

- **The chat is the centre.** Tools give the chat eyes and hands. They never replace it.
- **Every tool starts from a session.** The agent opens it. A session can run several tools at once.
- **Context flows both ways.** The human points at the visual, and that reaches the agent. The agent works on the visual, and the human sees it live.
- **Work flows between jobs.** One session can move from a support case, to a wider investigation, to a fix, to a release.
- **No repo needed unless the job needs one.** An investigation can start outside any repo.
- **Code and infrastructure first.** Docs may come later, but are not the main focus.

**Example session:** The agent writes code while you review it in ExoBranch on a second screen. In the same session,
ExoRelease watches the release before it. Later, a new session starts outside any repo for a customer support case.
ExoInsights shows that the issue affects many customers.

**To plan for:**

- Jobs can outlast a session. Tool state must survive, and a new session must pick it up.
- Several tools open at once need a small session overview: which tools are open, and which need you.
- Check that no Claude Code command or popular plugin already uses /exo.

## Naming

The suite is called **Exo**, from exoskeleton: a frame that gives you extra strength. Exo gives the agent chat eyes and
hands. The category is an agent engineering environment, because the jobs go beyond development: review, release,
support and infrastructure.

Each tool is one word: Exo plus its subject. There are no second names.

| Tool | Command | Job | Was |
| --- | --- | --- | --- |
| ExoBranch | `/exo branch` | Review a branch before it merges | BranchView |
| ExoRelease | `/exo release` | Make sure a change is released, and the follow-ups are done | Release Tracker |
| ExoInsights | `/exo insights` | Investigate and report on an issue | Investigation Workspace |
| ExoMessageBus | `/exo bus` | Work with Service Bus queues, topics and dead letters | Service Bus explorer |

`/exo` on its own shows which Exo tools are open in this session, and which ones need you.

**To revisit before implementation:** two other naming patterns are liked, and may replace the names above.

| Current | Verb first | Role |
| --- | --- | --- |
| ExoBranch | `/exo review-code` · Review code | Exo Code Reviewer · `/exo review` |
| ExoRelease | `/exo watch-release` · Watch release | Exo Release Watcher · `/exo release` |
| ExoInsights | `/exo investigate-issue` · Investigate issue | Exo Issue Investigator · `/exo investigate` |
| ExoMessageBus | `/exo explore-messages` · Explore messages | Exo Message Explorer · `/exo messages` |

## Decisions at a glance

Companion tools are local web pages that sit beside a Claude Code session. The human and the agent share context
through them. ExoBranch, formerly BranchView, is the first. ExoRelease, ExoInsights and ExoMessageBus follow.

All of them share one platform, taken out of ExoBranch.

| Decision | Choice |
| --- | --- |
| Process model | One tool, one process, own web API and React app |
| Shared server code | A .NET library, taken out of `src/BranchView` |
| Shared UI code | An npm package of React parts |
| Where they live | The same repo as BranchView, published to the same NuGet feed |
| MCP tools | A common core toolset, plus domain tools per tool |
| Conversation tab | Common, from the shared UI package |

## Process model

Each tool runs as its own process, like ExoBranch today. One process holds the MCP server, the web API and the built
React app.

**Why not one host for all tools:** one host would give one port and one browser tab. But all tools would release
together, teams would step on each other, and one bad module could break all tools.

**What one process per tool gives:**

- Each tool ships alone, on its own version.
- A bug in one tool does not break the others.
- Each team owns its tool fully. For example, a colleague owns ExoMessageBus.
- ExoBranch keeps its design. Only its name changes.

## Shared packages

Two packages, both taken out of ExoBranch. The name `Talary.Exo` is a placeholder.

| Package | Holds |
| --- | --- |
| .NET library | MCP server on stdio with logging to stderr only; web server on 127.0.0.1 and a random port; session token and `Host` header checks; Server-Sent Events; the blocking wait; local state save and resume; the Azure DevOps GET client with `az` sign-in |
| npm package | SSE hook; token handling; page layout; the conversation tab |

**Where they live:** in the same repo as BranchView, published through the same feed and pipeline as ExoBranch. Move them to
their own repo only if other teams need them later.

## MCP tools

The tools split into two layers. The core layer covers the loop between the human and the agent, which is the same in
every tool. The domain layer covers what each tool is about.

**Core tools (shared library, same in every tool):**

- Open or resume a session. Returns the page address.
- Wait for feedback. Blocks until the human acts.
- Reply in a thread.
- Set an item's status, for example resolved, confirmed or approved.
- Get the human's current selection or context.
- Close the session.

**Domain tools (per tool):**

| Tool | Examples |
| --- | --- |
| ExoBranch | Diff, files, commits |
| ExoRelease | Track a change, set follow-ups |
| ExoInsights | Add evidence, add a finding, show a chart |
| ExoMessageBus | Read a queue, draft a message |

**How they connect:**

- The core works on a generic item with a thread and a status. Each tool decides what an item is: a diff comment, a pipeline stage, a finding, a draft message.
- The core sends events over SSE. Each tool's React app decides how to show them.
- The C# MCP SDK registers tools from more than one class. The library adds the core tools. Each tool adds its own with `WithTools<T>()`.
- Claude Code puts the server name in front of each tool name, for example `mcp__exobranch__wait_for_feedback`. Two tools running at once do not clash.

**Skills:** one shared skill explains the core loop. Each tool's own skill explains only its domain.

## Conversation tab

ExoBranch's conversation tab becomes common. It moves into the npm package. The frame is the same in every tool. Only
the content changes.

**Common in every tool:**

- The list of threads, newest activity first.
- Messages from the human and from the agent, with Markdown bodies.
- Thread status and the status filter.
- Reply, resolve and reopen.
- Live updates over SSE.

**Different per tool:**

- The anchor preview at the top of each thread. Each tool gives the package a small React component for it: a diff hunk, a pipeline stage cell, a chart, a draft message.
- The status names. For example, an investigation uses open, confirmed, rejected and inconclusive.

**Data shape:** a thread has an id, an item type, an item reference, a status and a list of messages. The item type
picks the anchor component. The server stores threads the same way in every tool.

## Contexts

One session can work on more than one thing at once: several repos, several Service Bus namespaces, several cases. Each
of these is a **context**. Every Exo tool can hold many contexts in one session.

| Tool | A context is |
| --- | --- |
| ExoBranch | A repo, with its branch under review |
| ExoRelease | A repo, with the changes being watched in it |
| ExoInsights | A case |
| ExoMessageBus | A namespace in one environment, such as `prd` or `stg` |

### Keeping the agent clear

- **Every thread belongs to one context.** It is set when the thread starts, and it never changes.
- **Every message to the agent starts with its context,** in one fixed format, for example: `repo: cargo-api · path: C:\src\cargo-api · branch: 248593-… · file: src/…/InspectionAggregate.cs · lines 20–28`.
- **The local path is always included,** so the agent acts in the right folder. Editing the wrong repo is the main risk.
- **Replies go by thread ID.** The tool knows each thread's context, so a reply cannot land in the wrong one.
- **The wait call groups feedback by context,** for example "2 comments on cargo-api, 1 on cargo-infra".
- **The tool checks actions against the thread's context.** If they do not match, it refuses and says why.

### What the human sees

- **A Session tab,** first in the tab bar: one card per context, with its status.
- **A context switcher** in the header, with a status dot per context.
- **A context tag** on every thread, and a context filter in the Conversation tab.

### One shared Session tab, filled by each tool

The Session tab works like the Conversation tab: the frame is shared, and each tool fills in its own specifics.

| Shared, in the platform package | Supplied by each tool |
| --- | --- |
| The card grid and the switcher | What a context is called: repo, case, namespace |
| Ordering: needs you first, then waiting, in progress, done | A mapping from its own states to those four levels |
| The combined banner across all contexts, coloured by the worst level | The plain-words status line for each card |
| Context tags and the Conversation filter | The card body, as a small component: environment chips, files left to review, queue depths |
| Links between contexts, drawn the same way | What a link means: release order, a shared package, a message flow |
| The thread button on each card | Which actions a card offers |

A tool sends each context to the platform in one shape: ID, type, label, local path or address, level, status line,
and its own summary data. The platform orders, colours and links them. The tool's component draws the summary.

## Thread button

Anything you can point at, you can talk about. One button, the same in every Exo tool, starts a thread. It comes from
the shared npm package, with the thread view and the Conversation tab.

**Where it sits:** always at the top left of every object a tool makes anchorable: before a card's title, at the start
of a code line, at the top left of a pipeline stage or timeline event. For example: a code line in ExoBranch, a
pipeline stage in ExoRelease, a case, finding, evidence card, chart window or timeline event in ExoInsights. Each tool
decides which objects get one.

**When it shows:** on hover or focus with a mouse. Always on touch screens. Always when the object has a thread.
Reachable with the keyboard.

**The button shows the thread state:**

| State | Look |
| --- | --- |
| No thread yet | Speech bubble with a plus |
| Threads exist | Filled bubble with the message count |
| Agent replied, not read | A dot on the bubble |
| Waiting for the agent | A small clock on the bubble |

**On click:** a composer opens next to the object, with the anchor at the top. The message goes to the agent with its
anchor. The thread also shows in the Conversation tab.

**Active threads are expanded by default.** An open thread is a conversation in flight. An open thread shows inline,
directly under its anchor, fully expanded with its messages and reply box. There is no separate thread rail. The
Conversation tab is the one list of all threads: each thread there carries a snapshot of its anchor, so it reads on
its own. A resolved thread collapses to its button. You can open it again at any time.

## Ideas from similar tools

These ideas apply to all companion tools. Ideas for one tool are in that tool's design doc.

| Idea | Seen in | For the platform |
| --- | --- | --- |
| Hooks open the UI at the right moment | [Plannotator](https://plannotator.ai/blog/welcome/) opens on ExitPlanMode | Claude Code hooks open a tool, for example ExoRelease after a push |
| Share with a colleague, import their comments | [Plannotator](https://www.claudepluginhub.com/marketplaces/backnotprop-plannotator) | Export a session for a colleague; their comments come back as threads |
| Repeatable workflows as MCP Prompts | [Hugging Face MCP course](https://huggingface.co/learn/mcp-course/unit3/github-actions-integration) | Each tool ships its standard follow-ups as MCP Prompts |
| Point at the thing, send it to the agent | [UI Annotator](https://mcpmarket.com/server/ui-annotator) | Already the core of every tool: selection goes to the agent as context |
