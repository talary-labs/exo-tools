# Proposal

## Why

A real watch of PR 114066 went wrong in three ways. The pull request completed, but the agent heard nothing, because
no pipeline on main deploys that repo and ExoRelease only spoke up on a failure, a wait, a stuck stage or Prod. While
it waited, the agent got three "released" notices about another repo's watches. Another Claude session had started
those watches the day before, and nobody had taken their notices. Then the agent set a bug to Resolved, but the team
closes bugs, tasks and stories with Closed.

## What Changes

- The agent is told when a watched pull request merges, with the follow-ups for that moment. A repo that no pipeline
  deploys is done at merge, and the agent is told so.
- The engineer and the agent can set follow-ups for "When the pull request merges".
- A new session hears only about the repos it opened. Notices left from an earlier session wait until a session opens
  their repo.
- The agent closes a work item with the state the team uses for done, and checks a watch's status before it reports it.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-follow-ups`: a fifth outcome, merged; notices reach only the session that opened their repo.
- `exorelease-agent-tools`: the skill's rules for closing work items and for reporting status.

## Impact

- ExoRelease outcomes, notices and skill text; the page's follow-up form.
- `Exo.Platform` feedback: a tool can hold back notices about contexts the agent has not opened.
