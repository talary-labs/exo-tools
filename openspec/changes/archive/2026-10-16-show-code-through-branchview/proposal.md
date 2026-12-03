# Proposal

## Why

The agent explains code in the chat by pasting it or by naming a file and a line. The developer then has to find the code by hand. BranchView can already open the page at those lines, but the agent only does so when a review is already open, which in practice means only when the developer asked for BranchView by name.

## What Changes

- Whenever the agent shows, explains or discusses specific lines of code in a git repo, it links them in BranchView, even when the developer did not mention BranchView.
- If no review is open yet in the conversation, the agent opens one on the current branch first and says in one line why the page opened.
- Each link also names the file and lines in its text, so the chat still makes sense after the session ends.
- The agent pastes code only when the developer asks for it, or for a line or two that a sentence needs.
- When BranchView cannot show the code (not a git repo, a file outside the branch, the branch held by another session), the agent names the file and lines as before and never takes over another session for this.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `agent-review-tools`: the agent instructions make BranchView links the default way to show code.

## Impact

- Skill file and server instructions only. No tool, server or page change.
