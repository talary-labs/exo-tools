# Proposal

## Why

The branch viewer lets a developer read what an AI agent wrote, but not answer it. Today the developer copies file names, line numbers and remarks into the agent's chat by hand, then checks by hand that each remark was dealt with. We want the developer to comment in the diff, send all comments to the agent in one go, see the agent's fixes and replies land on the same page, and repeat until they approve the branch.

## What Changes

- The developer can comment on a line or a range of lines on either side of a diff, and on any file in whole-repo mode.
- New comments are drafts. Drafts stand out, can be edited or deleted, and are only seen by the agent once the developer sends them.
- One "Send to agent" button sends every draft as one batch. An "Approve" button tells the agent the review is finished.
- Comments form threads. The developer and the agent can reply in a thread. Each comment shows who wrote it (You or Agent). Threads can be resolved, and resolved threads fold away.
- A comment stays attached to the code it was written on. When new commits land, a comment whose lines did not change moves with them; a comment whose lines changed is marked outdated.
- Comments, threads and the send history are kept with the review, so they come back when the review is opened again.
- The page updates by itself when the agent replies, resolves a thread or commits, and shows whether the agent is waiting for the developer.
- An AI agent such as Claude Code can drive the review through a set of tools: open a review, wait for the developer's feedback, reply to a comment, refresh after committing, read the review's status, and close the review.
- The feedback the agent receives carries enough context (file, side, lines, commit, the code itself and what the comment answers) that the agent does not need to open the file to understand it.
- Running `branchview` with no arguments now starts the agent connection instead of printing help.

## Capabilities

### New Capabilities

- `review-comments`: how comments and threads are written, kept as drafts, sent, replied to, resolved, approved, stored, and kept attached to code across new commits.
- `agent-review-tools`: the tools an AI agent uses to run the review loop, and what each tool returns.

### Modified Capabilities

- `review-page`: the page shows threads in the diff, the send and approve controls, the agent's waiting state, live thread updates and the closed state. These are added requirements; the existing page requirements do not change.

## Impact

- The tool gains an agent connection over standard input and output, using the official MCP SDK for .NET (new package from nuget.org).
- The review state file gains comments, threads and send history, in a new format version. Existing state files are upgraded when read.
- The HTTP API and the page's live update events grow; nothing existing is removed or renamed.
- Claude Code (or any MCP client) can be configured to start `branchview`.
