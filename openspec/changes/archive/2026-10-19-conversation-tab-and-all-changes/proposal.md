# Proposal

## Why

Feedback from reviewing the BranchView pull request in BranchView itself:

- The talk between the developer and the agent is spread over the files. To see what the agent answered, the developer opens each file. The Agent Notes tab shows only notes, and it is hidden when the agent only sends links.
- Drafts can only be found in their files, so the developer cannot check them all before sending.
- The developer reads the diff one file at a time. There is no way to read the whole branch from top to bottom, as a pull request page allows.
- A review finished on 17 Oct stayed finished. Closing and opening it again did not change that, and the page has no control to undo a finish. The agent's watcher then stopped at once, so the agent could not pick up new comments.
- A Markdown file can only be read as lines. Tables, task lists and strikethrough showed as plain text in comments and in the pull request description, although Azure DevOps renders them.
- After the agent handled a batch, the developer had to open each thread to see what the agent did with each comment.
- A comment the developer was still typing was lost when they opened another file to look something up, and the tree gave no sign of where it had been.
- Dark mode has higher contrast than the developer's editor, and its colours do not match VS Code.

## What Changes

- The Agent Notes tab becomes a Conversation tab. It lists the drafts with a send control, the sent comments the agent has not answered, the threads that wait for the developer, the threads that are done, and the agent's notes.
- A node at the top of the file tree opens an All changes view: every changed file's diff, one after the other.
- A finished review can be reopened from the page. An agent that opens a closed review again starts a new round, so an old finish no longer ends it.
- A Markdown file has a Preview control that shows it as rendered text.
- Comments, notes, the pull request description and the preview render Markdown with the same rules as Azure DevOps.
- A Theme list offers themes by name: GitHub Light and Dark, VS Code Light and Dark, and Azure DevOps Light and Dark, plus System. System uses VS Code Dark on a dark system, so dark mode matches the developer's editor.
- After each batch, the agent tells the developer in the chat what it did for each comment, in one short line per comment.
- A comment that is typed but not saved stays in its editor while the developer browses, and after a reload in the same tab. The tree marks its file, and the Comments filter keeps that file.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `review-page`: Conversation tab, All changes view, reopen control, Markdown preview and rendering.
- `review-comments`: reopening a finished review.
- `agent-review-tools`: opening a closed review starts a new round.
- `code-pointers`: notes are listed on the Conversation tab.
- `agent-skill`: the agent reports its action for each comment in the chat.

## Impact

- Server: reopen route, finish withdrawn on reopen. Page: tabs, tree, file view, header, Markdown renderer. Skill and server instructions.
