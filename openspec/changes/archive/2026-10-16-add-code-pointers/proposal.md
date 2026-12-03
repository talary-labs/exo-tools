# Proposal

## Why

When the agent explains code in the chat, it names files and line numbers in plain text, and the developer has to find them by hand. With the review page open next to the chat, the agent could point straight at the code it is talking about. Today it has no way to do that.

## What Changes

- The agent can put links in its chat answers that open the review page at a file and highlight a range of lines.
- The agent can attach a short note to such a link, so the page shows the agent's explanation next to the highlighted lines.
- Notes are hidden in the diff. A note shows when the developer opens its link, or picks it from a short list of the agent's notes for this session.
- Notes belong to one agent session. They are never sent back as review feedback and disappear when the session ends.
- If the developer replies to a note, the reply becomes a normal comment thread for the agent.
- The agent is told to point only at code it is actually discussing, and the number of notes per session is capped, so the agent cannot flood the review with notes.

## Capabilities

### New Capabilities

- `code-pointers`: links from the chat to lines in the review, the agent's notes on those lines, their lifetime and their limit.

### Modified Capabilities

- `review-page`: opening the page from a pointer link, showing the highlighted lines and the note, and the list of the agent's notes.
- `agent-review-tools`: the tool the agent uses to make a note and get its link, and the guidance on when to use it.

## Impact

- Server: a pointer link format, an in-memory note store per review, one new MCP tool, a route to read notes.
- Page: link handling, highlight, note card, notes list, reply to a note.
- Skill file and MCP server instructions.
- Builds on the review page and threads. It does not depend on working tree mode but works with it.
