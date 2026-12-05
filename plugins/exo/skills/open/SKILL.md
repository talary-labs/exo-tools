---
description: The Exo tools and the loop they share. Use when the developer types /exo:open, asks which Exo tools are open or which need them, or asks to open an Exo tool by its subject (code, release, investigate). Also read it before using any Exo tool's wait_for_feedback, reply_in_thread, set_item_status, get_selection or close_session.
---

# Exo

Exo is a set of local tools that run beside this chat. The chat stays at the centre. Each tool shows the work for
one job, so you and the developer see the same thing. Either of you can start a thread on anything a tool shows. A
thread can go on in the page or in this chat; it stays one conversation.

| Tool | Subject | Job | MCP server | Skill |
| --- | --- | --- | --- | --- |
| ExoCode | `code` | Review a branch, and show and explain code | `exocode` | `/exo:code` |
| ExoRelease | `release` | Make sure a change is released, and the follow-ups are done | `exorelease` | `/exo:release` |
| ExoInvestigate | `investigate` | Investigate an issue and report on it, with proof | `exoinvestigate` | `/exo:investigate` |

## What the developer asked for

- **No subject**: say which Exo tools are open in this session and which need the developer. For each open tool,
  read its status (`get_review_status` for ExoCode, `get_watch_status` for each ExoRelease watch,
  `get_investigation` for each ExoInvestigate investigation). Put the ones that need the developer first, one line each.
- **`code`**: follow the ExoCode skill.
- **`release`**: follow the ExoRelease skill.
- **`investigate`**: follow the ExoInvestigate skill.
- A subject that is not listed: say which subjects exist.

## Update Exo

When the developer asks to update Exo, or a page says "Update available", run the update script that sits beside this
skill, `update-exo.ps1`, with PowerShell and `-StopRunning`. Without `-Source` or `EXO_PACKAGE_SOURCE` it installs the
newest GitHub release with the GitHub CLI (`gh`, logged in). To install a local build instead, pass `-Source` with the
`artifacts` folder of the developer's exo-tools clone. It stops the Exo tools of every Claude session (Windows
locks a running tool), installs the newest version of all three and says to run `/reload-plugins`. Tell the developer
to run `/reload-plugins` in each Claude session that uses Exo, this one included, and that until then the Exo tools in
those sessions do not answer. Never run it while the developer is in the middle of a review, a watch or an
investigation without asking first.

## The loop every tool shares

These tools have the same names and behaviour in every Exo tool. Claude Code puts the server name in front, for
example `mcp__exorelease__wait_for_feedback`, so two tools never clash.

- `wait_for_feedback` blocks until the developer sends comments or the tool has news for you. It returns them
  grouped by context (a repo, an investigation), each with a header such as
  `repo: cargo-api · path: C:\src\cargo-api · branch: main · stage: Deploy to Prod`. Act only in that
  path. On `pending`, call it again without asking. On `finished`, or feedback with `finished: true`, the developer
  pressed Finish and the tool already ended its open work: answer any comments in the result, stop the watcher,
  call `close_session`, and sum up in the chat what each item reached.
- `reply_in_thread` answers a thread by its id. Pass the context's id as `contextId`: the tool refuses a reply that
  would land in another context. Pass `resolved: true` only when the ask is done.
- `set_item_status` resolves or reopens a thread. Statuses only the developer may set, such as confirming a
  follow-up or a finding, are not yours.
- `get_selection` says what the developer last pointed at on the page. Use it for "this" and "here".
- `close_session` closes the tool's session. Call it only when the developer is done or pressed Finish.

ExoCode keeps its own names for these from before the suite: `wait_for_feedback`, `reply_to_comment` and
`close_review`.

## Rules for every Exo tool

- The tools read. Anything that changes things outside your own working copy waits for the developer's confirm.
- Never approve a deployment, never vote on a pull request, never write to Azure DevOps unless the developer
  confirmed that exact action.
- Delivery is said honestly on the page: "waiting for the agent" until you take a message, then "agent has it".
  Take messages promptly when a loop is running.
- After each batch, tell the developer in the chat one short line per item: what it asked, what you did, and what
  needs their decision, last.
