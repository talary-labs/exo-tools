# ExoInvestigate

Investigate an issue with an AI agent, in a page beside the chat. Every query is kept as evidence with its rows, every
conclusion is a finding with its proof, only you confirm a finding, and the report is built while you dig.

ExoInvestigate runs read-only KQL on Log Analytics, App Insights and ADX with your Azure CLI sign-in. It refuses
management commands, caps and times out every query, and runs nothing until you confirm the scope. The agent reads
service MCPs through the MCP gateway and sends the results to ExoInvestigate as evidence.

## Use

Install the `exo` Claude Code plugin and ask Claude to investigate something in ExoInvestigate, or type `/exo:investigate`.
The developer's investigation skill, when one is installed, stays the method; ExoInvestigate is where the work shows.

By hand, to look at the investigations saved on this machine:

```sh
exoinvestigate open
```

`exoinvestigate watch` waits until something waits for the agent, prints one line and ends, for an agent that keeps
chatting while it waits.

## What you need

- .NET 10.
- The Azure CLI, signed in with `az login`, with read access to the workspace, App Insights instance or ADX cluster.

## Where things are kept

Investigations are saved on this machine in `%LOCALAPPDATA%\Exo\exoinvestigate` (`EXO_STATE_DIR` overrides): the state,
and one folder per investigation with every query's rows and the finished report. Nothing is written to a repo.

The behaviour is specified in `openspec/specs/exoinvestigate-*` in the Exo repo.
