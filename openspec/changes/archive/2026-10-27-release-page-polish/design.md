# Design

## Context

See proposal.md. Found on the real watch `w9a174bbb` (Contoso.Cargo.Inspection, commit 4e9e582):

- The watch was started from a commit, so `WatchRecord.PullRequestId` is null and `WatchAnalysis.RunsOfAsync` never
  adds the PR validation run (run 415 for PR 111456), although the snapshot holds it.
- `.map-cell.band-prd` mixes `--env-prd` (navy `#0a3069`) at 9% into the page, which reads as grey; Staging mixes the
  brighter `--env-stg`.
- The key is `MapLegend` in `WatchPage.tsx`, drawn under the map. ExoCode's keyboard help uses `Dialog` from `@exo/ui`.
- The banner's environment chips come from `StatusBanner.Environments`; the Session tab's watch summaries use them too.

## Goals / Non-Goals

**Goals:** the items in the proposal, each verified on the real watch's copied state.

**Non-Goals:** drawing pipelines that did not run for the change (the engineer chose to leave them off, unmentioned);
changing which runs carry the change.

## Decisions

### The pull request from the merge message

`PullRequests.FromMergeMessage(title)` reads Azure DevOps' merge messages, "Merge pull request 111456 from ..." and
"Merged PR 111456: ...". `WatchAsync` stores it when no pull request was given, and `RunsOfAsync` and the view use
`watch.PullRequestId ?? FromMergeMessage(watch.Title)`, so watches saved before this change gain their PR line too.

Alternative: ask Azure DevOps for the pull request whose merge commit is the change. Rejected for now: another read on
every refresh, and the merge message is how Azure DevOps names it.

### The banner's state

`StatusBanner` gains `State` (a stage state): failed, passed (released and passed), waiting, stuck, running, or not
started (nothing picked the change up yet, or waiting for the next stage). The page draws a large `stage-node` with that
state's class, so the banner and the key share one look. The page stops drawing `environments`; the field stays for
the Session tab.

### Bands

`band-dev`, `band-stg` and `band-prd` mix `--env-stg` at 5%, 9% and 14%, so the tint deepens toward Prod in every theme.
Head labels keep their own environment colour.

### Covered is amber

`.state-covered` uses `--level-waiting` for the cross, the dashed ring, the pill and the details border.

### Key dialog

A "Key" button with the help icon sits in the map heading, with a tooltip. It opens `Dialog` titled "Map key" listing
each state with a small `stage-node`, one large node per environment, and the dashed line.

### Merge into the other rows

After a PR row, every non-PR row's first cell starts with a short solid connector marked `merge-in`, drawn from the
row's left edge, so each line reads as starting from the merge.

### Short names

`WatchAnalysis.ShortName(name, repoName)` drops a leading `<repo name> - ` or `<repo name>-` (ignoring case) and keeps the
name when nothing is left. `MapRow.PipelineName` and `PipelineRow.Name` carry the short name, so the banner, strips and
notices use it too.

### Tooltips everywhere

`TabItem` gains a required `hint` that the tab shows as its `title`. `@exo/ui` exports `untitledControls(root)`, which
lists every `button`, `a[href]`, `select`, `input` and `[role=tab]` with no `title` (or `aria-describedby` tooltip). Each
page's main test renders its views and expects none. Missing titles are added where the test finds them.

### Theme follows into open pages

`useTheme` reads the cookie again on `focus` and `visibilitychange` and applies it when it changed. Pages on other
ports cannot share `storage` events, so coming back to the page is the moment to check.

### Follow-up form

The "Changes things" check box goes. The page sends `changesThings: true`; the server already confirms what the
engineer adds, so the follow-up shows as confirmed.

## Risks / Trade-offs

- [A squash merge with a custom message names no pull request] → The map shows no PR line, as before.
- [The tooltip test only covers what the tests render] → Each page's main views are rendered; dialogs opened in tests
  are checked too.
