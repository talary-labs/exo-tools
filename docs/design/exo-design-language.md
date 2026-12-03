# Exo design language

The look and the parts every Exo tool shares. The behaviour is specified in
`openspec/specs/exo-design-language` and `openspec/specs/exo-design-ethos`; this page is the builder's reference:
where each part lives, which colour token to use, and the checklist for a new tool. ExoCode (was BranchView) set
this language; ExoRelease is the first tool built from it.

## Where it lives

| Part | Package | File |
| --- | --- | --- |
| Colour tokens, the six themes, base, header, tabs, buttons, threads, Conversation, Session, levels, thread button | `@exo/ui` | `packages/exo-ui/src/styles/exo.css` |
| Theme list, System choice, shared preferences cookie | `@exo/ui` | `src/theme/prefs.ts`, `src/theme/useTheme.ts`, `src/theme/ThemePicker.tsx` |
| Icons (Octicon style, 16 px) and tool marks | `@exo/ui` | `src/icons/icons.tsx` |
| Header (`ToolHeader`), drop-down of the session's work (`ContextSwitcher`), agent status (`AgentStatus`, `agentActivity`) | `@exo/ui` | `src/layout/ToolHeader.tsx`, `src/layout/AgentStatus.tsx` |
| Tabs, status explainer, dialog | `@exo/ui` | `src/layout/*`, `src/lib/Dialog.tsx` |
| Comment, editor, author badge, thread card, delivery line | `@exo/ui` | `src/conversation/CommentParts.tsx`, `ThreadCard.tsx`, `delivery.ts` |
| Thread button and its four states | `@exo/ui` | `src/conversation/ThreadButton.tsx` |
| Threads under an anchor, new-thread editor | `@exo/ui` | `src/conversation/AnchoredThreads.tsx` |
| Conversation tab frame and sections | `@exo/ui` | `src/conversation/ConversationTab.tsx`, `conversation.ts` |
| Session tab, levels, banner | `@exo/ui` | `src/session/SessionTab.tsx`, `src/conversation/types.ts` |
| Live updates with backoff, HTTP helpers | `@exo/ui` | `src/live/liveConnection.ts`, `src/api/http.ts` |
| Markdown as Azure DevOps renders it | `@exo/ui` | `src/lib/RichText.tsx` |
| Cards (`.card`, `.card-head`), chips (`.chip`, environment chips `.chip.env-dev/stg/prd`), fact lists (`.facts`), stacks and a side column (`.stack`, `.with-side`), the eyebrow label | `@exo/ui` | `exo.css` |
| Controls at the right of the tab bar, such as Finish investigation | `@exo/ui` | `Tabs` `end` slot |
| Finish in the header: asks first, ends the session's work, tells the agent (ExoCode's Finish review is its own form) | `@exo/ui` | `src/layout/FinishButton.tsx`, `POST /api/finish` |

A tool imports `@exo/ui/styles.css` before its own stylesheet, and its own stylesheet only adds what its job needs
(ExoCode: tree and diff; ExoRelease: the map, chips and follow-ups; ExoInvestigate: the tree, finding and evidence
cards, the timeline and the report).

ExoInvestigate adds two looks every evidence-based tool should reuse: a strength chip on every piece of proof ("log only"
plain, "in the stream" blue, "from the service" purple, "unbacked" red outline) and a status chip on every finding
(open amber, confirmed green, rejected grey and struck through, inconclusive dark grey).

## Themes

GitHub Light is the default and the first paint. The theme list is: System, GitHub Light, GitHub Dark, VS Code Light,
VS Code Dark, Azure DevOps Light, Azure DevOps Dark. System resolves to GitHub Light or VS Code Dark. The choice is
stored in one cookie, `exo_prefs`, so it follows the engineer across tools (cookies ignore the port). Each theme
redefines the same tokens on `:root[data-theme=…]`; never hard-code a colour in a tool's CSS, use a token.

## Colour tokens and what they mean

| Token | Meaning | Use for |
| --- | --- | --- |
| `--level-needs-you`, `--level-needs-you-bg` (red) | Needs you | Failures and blocks only |
| `--level-waiting`, `--level-waiting-bg` (amber) | Waiting, or covered | Approvals, queued, waiting for a person; a failure a later run covered (with a dashed ring) |
| `--level-in-progress`, `--level-in-progress-bg` (blue) | In progress | Running |
| `--level-done`, `--level-done-bg`, `--success` (green) | Done, passed | Passed stages, solid connectors, Finish and Confirm buttons (`button.finish`) |
| `--accent` (blue) | Action | Send to agent and other primary buttons (`button.primary`) |
| `--fg-subtle` (grey) | Not started or not run | Not run, dashed connectors |
| `--agent`, `--agent-bg` (purple) | The agent | Agent author tag, agent marks, threads with the agent |
| `--claude` (Claude orange) | The suite | Tool marks, unread dot |
| `--env-dev`, `--env-stg`, `--env-prd` | Environments, one blue darker toward Prod | Environment rings, bands and chips |

## Page frame

1. Header (`ToolHeader`): tool mark and name, the drop-down of the session's work (`ContextSwitcher`: one entry per
   piece of work, "Kind: name", a hint such as the worktree, "needs you", the level dot of the one shown, entries of one
   repo grouped), a short session summary, spacer, the tool's facts (such as an environment chip), theme picker, agent
   status, Send to agent with the draft count, then the tool's own buttons. A tool's own rows go under it (ExoCode:
   repo, pull request, branch and base, Finished at, mode, viewed).
   The agent status (`AgentStatus`) has five values, each explained in its panel: Closed (or "Review closed", "Session
   closed"), Agent is waiting, Agent is working, Sent, not taken yet, Agent is not waiting. The agent is waiting while it
   blocks on a wait or its watcher checks, and for 5 seconds after, so the status does not flicker between checks.
2. Tabs (`Tabs` from `@exo/ui`): icon on every tab; Session first, the tool's own tabs, Conversation last.
3. Warnings (`.warning`) under the tabs: the tool stopped answering, a read failed, an action failed.
4. Content. The Conversation tab sits in `main.tab-page` with no extra padding or width limit, so it looks the same in
   every tool.

## Tooltips

Every button, tab, link, drop-down, check box and other control has a `title` that says what it does or shows, in plain
words, beyond its label ("Stop following this change; the agent is no longer told about it"). A text box with a
placeholder counts as explained. `TabItem.hint` is a tab's tooltip. Each page's main test renders its views and expects
`untitledControls(document.body)` from `@exo/ui` to be empty.

## Theme

The theme is one cookie shared by every tool. A page reads it again when it gets focus, so an open tab follows a theme
picked in another tool.

## Words

Plain, short, one idea per sentence. Say where the thing is and what moves it on: "Waiting for approval to deploy to
Prod", "Failed at Staging (Staging Deployment)", "Released to Prod". Use the domain's own words (ExoRelease: pipeline,
run, stage, environment). Never a status code or an internal name.

## Threads

- The thread button sits at the top left of every anchorable object; wrap the object in `.anchorable` and place
  `ThreadButton` first. It shows on hover or focus, always on touch, always once there is a thread.
- Open threads show expanded directly under their object with `AnchoredThreads`; no thread rail.
- Each thread stores a snapshot of its anchor (title, subtitle, detail) so the Conversation tab reads on its own.
- Every thread belongs to one context; pass `contextId` when you start it.
- Delivery: sent comments carry `delivered` and the card says "Waiting for the agent" or "Agent has it".

## Checklist for a new tool

1. Name the job in one line, and the artefact screen it replaces (see the ethos spec).
2. Server: reference `Exo.Platform`; build the page with `ExoWebApp.CreateBuilder` and `UseExoBasics`, run it with
   `LocalWebServer`, keep threads in a `Conversation` inside an `ExoSession`, register `CoreTools` beside your domain
   tools with `WithTools<T>()`, save state with `JsonFileStore` outside any repo, claim it with `ToolClaim`.
3. Every message to the agent starts with `ExoContextInfo.Header(anchor)`.
4. Page: depend on `@exo/ui`; use `ConversationProvider`, `ThreadCard`, `AnchoredThreads`, `ThreadButton`,
   `ConversationTab`, `SessionTab`, `ThemePicker`, `Tabs`, `connectLive`.
5. Map your states onto the four levels: needs you, waiting, in progress, done.
6. Read only. Anything that changes things waits for the engineer's confirm on the page.
7. Write the specs first, behaviour only, following `.claude/skills/openspec-authoring-guidance`.
