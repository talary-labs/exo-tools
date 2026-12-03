# Exo

An agent engineering environment: local tools that run beside a Claude Code session. The chat is at the centre. Each
tool shows the work for one job, so you and the agent see the same thing, and either of you can start a thread on
anything in the view. A thread can go on in the page or in the chat; it stays one conversation.

| Tool | Job | Status |
| --- | --- | --- |
| ExoCode | Review a branch before it merges | Ported from BranchView onto the shared platform; behaviour unchanged |
| ExoRelease | Make sure a change is released, and the follow-ups are done | First version |
| ExoInvestigate | Investigate and report on an issue, with proof | First version |
| ExoMessageBus | Work with Service Bus queues, topics and dead letters | Designed, not built |

## Start here

- What every tool promises: `openspec/specs/exo-design-ethos/spec.md`
- How every tool looks: `openspec/specs/exo-design-language/spec.md` and `docs/design/exo-design-language.md`
- How the conversation works: `openspec/specs/exo-conversation/spec.md`
- Decisions made, and what is still open: `docs/decisions.md`
- Working in the repo: `CLAUDE.md`

## Use

In Claude Code, add this repo's marketplace and install the one plugin:

```
/plugin marketplace add C:\dev\exo-tools
/plugin install exo@exo
```

First install the three tools once: `pwsh plugins/exo/skills/open/update-exo.ps1 -Source C:\dev\exo-tools\artifacts`
after `./build.ps1`. The plugin starts the
installed tools directly. The commands are `/exo:code`, `/exo:release`, `/exo:investigate` and `/exo:open`. Or just
ask Claude to "review this branch", "track this change until it is released" or "investigate this in ExoInvestigate".
Each build has its own version (`version.json`, counted from commits); a page says "Update available" when a newer
build is in the package source.

To try a tool by hand: `dotnet run --project src/ExoRelease -- open --repo <a repo folder>`, or
`dotnet run --project src/ExoInvestigate -- open` for the investigations saved on this machine.
