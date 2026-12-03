# Design

## Context

See proposal.md for the why. Today:

- ExoRelease and ExoInsights each write their header by hand in `App.tsx`, with a `context-switcher` select and a plain
  status span. ExoBranch has its own `Header.tsx`, its own theme select and the six-value `describeActivity`, wrapped
  in the shared `StatusExplainer`.
- The platform's `ExoSession.AgentWaiting` is set only inside `AgentFeedback.WaitAsync`. `PeekAsync`, which the
  platform `watch` command calls every 60 seconds, does not touch it. ExoBranch has the same split: `FeedbackWaiter`
  counts waiters in `WaitAsync`, not in `PeekAsync`.
- One ExoBranch process serves one Claude session and holds every review the session opened in `ReviewRegistry`, but
  the page only knows the review in its address.
- Both Conversation tabs already use `@exo/ui`'s `ConversationTab`. The difference is in the tools' styles: ExoRelease
  and ExoInsights wrap it in `.conversation-page` (max width 1100px) inside a padded `main`, and only ExoBranch's
  stylesheet colours `.agent-icon` in Claude orange.

## Goals / Non-Goals

**Goals:**

- One `ToolHeader`, one `ContextSwitcher` and one `AgentStatus` in `@exo/ui`, used by all three pages.
- A server-side presence count, so a running watcher keeps the agent waiting without flicker.
- ExoBranch lists the session's reviews and switches between them.

**Non-Goals:**

- No Session tab for ExoBranch. The drop-down is enough to move between reviews; a Session tab can follow.
- No browser tab groups.
- No change to how feedback is delivered or to any MCP tool's shape.

## Decisions

### The agent's presence, counted with a short grace

`ExoSession` gets `AgentPresence`: a count of active waits plus the time the last one ended. `WaitAsync` and
`PeekAsync` both enter and leave it. The agent is waiting while the count is above zero, or for 5 seconds after the
last wait ended. The `watch` command asks again within milliseconds of a 60 second peek ending, so the grace hides the
gap. When the count drops to zero, a timer fires after the grace and publishes `agent-status` only if nothing entered
again. ExoBranch's `OpenReview` uses the same `AgentPresence` class (moved into the platform) for `FeedbackWaiter`'s
wait and peek.

Alternative: mark the agent waiting from the watcher's own process with a heartbeat route. Rejected: a second way to
say the same thing, and the peek already arrives at the server.

### The five values are computed on the page from facts the page has

`@exo/ui` exports `agentActivity({ closed, waiting, threads, closedLabel })`:

1. closed: "Closed", or the tool's label ("Review closed", "Session closed").
2. waiting: "Agent is waiting".
3. a thread whose last comment is the developer's, sent and delivered: "Agent is working".
4. a thread whose last comment is the developer's, sent and not delivered: "Sent, not taken yet".
5. otherwise "Agent is not waiting".

ExoRelease and ExoInsights comments carry `delivered`, so the threads are enough. ExoBranch comments do not, so
ExoBranch keeps its own `AgentState` reducer (which tracks the last batch sent and the last batch the agent took) and
maps it onto the same five kinds. Both feed the one `AgentStatus` part, which owns the labels, the meanings and the
`StatusExplainer` panel.

Alternative: compute the value on the server and send it. Rejected for now: ExoBranch's server does not know about
batches being "worked on", and the page already has every fact.

### One header part with slots

`ToolHeader` takes the tool's icon and name, a `ContextSwitcher` (entries with id, label, kind, level, group and hint),
a summary, the agent status, the draft count and send action, and an `end` slot for tool buttons (ExoBranch's Quick
start and Finish review, ExoInsights' environment chip goes before the theme). A tool's second row is passed as
children. ExoBranch switches to `@exo/ui`'s `ThemePicker`, which already has the same look.

### ExoBranch's list of reviews

A new route `GET /api/reviews` returns the session's reviews: id, repo name, branch, base, worktree folder (the root's
folder name when the git folder is under `.git/worktrees/`), closed, and a level. The level is needs-you when the agent
waits on the review or a thread waits for the developer, done when it is finished or closed, otherwise in-progress.
The page loads it with the review and again on each live event. Picking an entry navigates to `/reviews/<id>` with the
token cookie already set, so a full page load is enough and every per-review state on the page starts clean.
Reviews of one repo share an `<optgroup>` named after the repo when the repo has more than one review.

### Conversation tab look

`.agent-icon { color: var(--claude) }` moves to `exo.css`. ExoRelease and ExoInsights drop `.conversation-page` and
render the tab in the same `tab-page` wrapper and padding as ExoBranch.

## Risks / Trade-offs

- [The grace keeps "waiting" for 5 seconds after the agent stops] → Short enough to be honest; the first comment
  sent in that window shows "Sent, not taken yet" once the grace ends.
- [A watcher started for a different tool does not count] → Each tool counts only its own watcher, which is what its
  page is about.
- [A full page load on switching review loses text typed in an editor and not yet saved as a draft] → Saved drafts
  live on the server. When any comment box on the page holds text, the switch asks before it leaves.
