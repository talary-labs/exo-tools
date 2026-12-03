# Proposal

## Why

BranchView was built as a last step before a merge: the agent opens a review, waits, and the developer reviews committed code. Developers now want to keep the review page open the whole time they work with the agent in a normal chat, and watch every change land against the default branch as it happens. Two things stop that today. The page shows only committed code, and the agent has to sit in a blocking wait to receive comments, so the developer cannot chat with it while the page is open.

## What Changes

- The review can show the working tree: uncommitted edits and new files appear in the diff against the default branch, and the page updates within a few seconds of a file being saved.
- The developer can switch the page between the working tree and committed code.
- Comments can be written on uncommitted code. They follow their lines as the files keep changing, and are marked outdated when their lines change, as they already are for commits.
- A new command waits in the background until the developer sends comments or approves, then ends. The agent starts it in the background, keeps chatting with the developer, and deals with the comments as soon as the command ends.
- The agent skill and the agent instructions describe this live companion loop next to the existing pre-merge loop. In the live loop the agent does not commit unless the developer asks.

## Capabilities

### New Capabilities

- `feedback-watch`: the background command that tells a chatting agent that comments or an approval are waiting.

### Modified Capabilities

- `branch-diff`: a review can compare the working tree, not only the branch tip, against the merge base.
- `review-page`: switching between working tree and committed code, and live updates on file saves.
- `review-comments`: comments on uncommitted code and how they follow later edits.
- `agent-review-tools`: opening a review in working tree mode and telling the agent how to start the watcher.

## Impact

- Server: review building, refresh trigger, thread anchors, a new HTTP route, a small session file in the git folder, a new `watch` command.
- Page: mode switch and labels.
- Skill file and MCP server instructions.
- No change for reviews opened in committed mode.
