# Proposal

## Why

The job is to see at a glance where a change is on its way to Prod. On a real watch of Contoso.Cargo.Inspection the
page got in the way: the Prod band looked grey and turned off next to a blue Staging band on a finished release, the
pull request's own pipeline was missing from the map, the key took a line of the page and had no icon for every item,
the banner repeated the environments as badges, every pipeline name repeated the repo's name, and a covered failure was
the same grey as a stage that never ran. The engineer also could not tell what some controls do without a tooltip, an
open tab kept its old theme after a change in another tool, and a follow-up the engineer typed asked whether it
"changes things" although the engineer had just asked for it.

## What Changes

- Environment bands are one blue, from light at Dev to deeper at Prod, so no band looks turned off.
- The map finds the change's pull request from a merge commit's message when the watch was started from a commit, so
  the PR validation run is the first line and leads into "Merged". Pipelines that did not run for the change stay off
  the map, with no mention.
- The key moves into a help dialog opened from the map, and every item in it has its icon. The line "Large stages are
  environments, light to dark blue toward Prod." goes.
- A failure covered by a later run is amber with a dashed ring.
- The status banner shows a large icon that matches the key, and no environment badges.
- Pipeline names drop the repo's name in front ("CICD", not "Contoso.Cargo.Inspection - CICD").
- A design rule: every button, tab, link and control has a tooltip saying what it does.
- An open page follows a theme chosen in another tool when the engineer comes back to it.
- The "Changes things" box goes from the form where the engineer adds a follow-up.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-watch`: the runs that carry the change, stage states, covered failures, the status banner and the map.
- `exorelease-follow-ups`: a follow-up the engineer adds has no "changes things" choice.
- `exorelease-pipelines`: pipeline names without the repo's name.
- `exo-design-language`: covered is amber, every control has a tooltip, the theme follows into open pages, the banner
  carries a large state icon.

## Impact

- ExoRelease server: pull request found from the merge message, shorter pipeline names, the banner's state.
- ExoRelease page: bands, banner, key dialog, covered look, follow-up form.
- `@exo/ui`: tab tooltips, theme follow, a check that every control has a tooltip; ExoCode and ExoInvestigate pages get
  the missing tooltips.
