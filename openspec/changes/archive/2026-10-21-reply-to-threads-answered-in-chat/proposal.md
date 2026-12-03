# Reply to threads answered in the chat

## Why

- When the agent asks a question in a thread and the developer answers in the chat, the agent makes the change but never goes back to the thread. The thread stays open with a stale question.

## What changes

- The skill tells the agent to reply in the thread with the developer's decision and what changed, and to resolve it when the change fully fixes the comment. On someone else's pull request the thread stays open, as before.

## Capabilities

- `agent-skill`: what the agent does with a thread the developer answered in the chat.
