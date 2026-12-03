# exocode-agent-skill design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Print the skill

- `exocode skill` writes the skill text to standard output and writes nothing else there.

## Requirement: The agent connection states the loop

- The short form of the loop is sent as the MCP server instructions when an MCP client connects.

## Requirement: The agent reports each comment's outcome in the chat

- "The instructions ExoCode gives the agent" are the MCP server instructions.

## Requirement: The skill covers someone else's pull request

- "The instructions ExoCode gives the agent" are the MCP server instructions.

## Requirement: The skill covers a tool that does not start

- Renamed from "The skill covers a server that does not start". The case is the exocode MCP server failing to start in Claude Code, for example because the pinned package version is not yet on the NuGet feed.
