# Agent explanations

## Why

- When the agent explains how code works, the explanation sits in the chat, away from the code. The developer reads it in one window and looks for the code in another.
- Agent notes put one short text next to one range of lines, but they last for one session, there is no way to clear them, and the agent seldom uses them.
- Every link the agent writes in the chat opens a new browser tab when the developer clicks it, even when the review page is already open.

## What changes

- The agent can explain code in BranchView: a title, a short summary, and a list of steps, each a range of lines with a note. The review page shows the explanation as a card on the Conversation tab, and each step's note under its lines in the diff.
- The developer can reply to a step. The reply starts a normal comment thread on those lines, which goes to the agent with the next batch.
- The developer can dismiss an explanation. All of its notes go away in one click.
- Explanations stay with the review until the developer dismisses them.
- When the agent points at lines or explains code, the open review page shows a small bar with a button to go there. The page never moves by itself.
- When the review page is open, the agent names lines as plain text in the chat instead of as links, so no new tabs open. When no page is open, it still writes links.
- Agent notes are removed. Plain pointer links stay.
- The skill and the server instructions tell the agent to use explanations whenever it describes code, as often as that helps, and to keep the chat to one line naming the explanation.

## Capabilities

- `code-pointers`: explanations replace notes; the agent's pointers and explanations reach the open page.
- `agent-review-tools`: a tool to explain code; the pointer tool loses its note and says whether a page is open.
- `review-page`: the explanation card, the step notes in the diff, the pointer bar, and counts and filters that include explanations.
- `agent-skill`: the guidance on showing and explaining code.
