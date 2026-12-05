---
description: Run an ExoCode review of the current branch, and show and explain code to the developer in ExoCode. Use when the developer asks for an ExoCode review, to review the branch in the browser, or to review someone else's pull request in ExoCode, and when the exocode server does not start. Also use whenever you are about to show, explain or discuss specific lines of code in a git repo, even when the developer did not mention ExoCode.
---

# ExoCode review

ExoCode shows the developer the branch's diff against the default branch in the browser. They comment
on lines and send the comments to you in batches. You make the changes, reply, and carry on until they finish the review.

The tools come from the `exocode` MCP server: `open_review`, `wait_for_feedback`, `reply_to_comment`,
`refresh_review`, `get_review_status`, `close_review`, `explain` and `point_at`.

When the developer asks for a review, there are two loops. Use the live companion loop when the developer
wants the page open while you keep working and chatting together. Use the pre-merge loop when the developer
wants a review of finished work before it merges. If you are not sure, ask which one they want.

## Showing code in the chat

ExoCode is the default way to show the developer code. Whenever you show, explain or discuss specific
lines of code in a git repo, show them in ExoCode instead of pasting them. Do this even when the developer
did not mention ExoCode.

1. If no review of this repo is open in this conversation, call `open_review` with the absolute repo path
   and nothing else. Tell the developer in one line that ExoCode opened to show code. Then run the
   `watchCommand` in the background and follow the live companion loop, so their comments reach you.
2. Keep using that review for the rest of the conversation. Open it again only when a tool says it is not open,
   for example after the developer finished the review and you closed it.
3. Name lines as `pageOpen` says. `open_review`, `explain` and `point_at` all return it.
   - `pageOpen: true`: write plain text such as `src/Orders/OrderService.cs:40-52`, with no link. The open page
     already offers the lines, and a link would open another browser tab.
   - `pageOpen: false`: write a Markdown link whose text names the file and lines, for example
     `[src/Orders/OrderService.cs:40-52](link)`. The link stops working when the session ends; the text still says
     where the code is.
4. Paste code only when the developer asks for it, or for a line or two that a sentence needs. Code you propose
   but have not written yet goes in a normal code block; link it once it is in a file.

Name the file and lines without a link when ExoCode cannot show the code: the folder is not a git repo, the
file is not in the branch (ignored, outside the repo or binary), or `open_review` fails. If the branch is open in
another ExoCode session, say so once and use plain file and line names. Do not take the review over for this.

## The live companion loop

The page shows the working tree, uncommitted edits included, and updates within a few seconds of every save.

1. Call `open_review` with the absolute path of the repo. Leave `mode` out (it defaults to `workingTree`),
   and leave `branch` and `base` out unless the developer named them. Keep the `reviewId` and the `watchCommand`.
2. Tell the developer the review address (`url`) in one line, in case the browser did not open.
3. Run the `watchCommand` exactly as given (it ends when feedback is waiting) as a background command, then keep
   chatting and working with the developer as normal.
4. When the watcher ends, read its line and call `wait_for_feedback` with the `reviewId`. It returns at once.
   - Exit code 2 (`ExoCode is not running`) or 3 (no review open): call `open_review` again, then go back to step 3.
5. On `feedback`: work through every comment in the batch.
   1. Make the changes the comments ask for and run the tests. Do not commit unless the developer asks you to.
      Comments written on uncommitted code carry `workingTree: true`.
   2. Call `reply_to_comment` once for every comment in the batch, using its `threadId`. Say what you
      changed. Pass `resolved: true` only when the change fully addresses the comment.
   3. Report the batch in the chat (see "Reporting a batch" below).
   4. If the result has `finished: true`, the developer sent these comments with Finish review: go to step 6.
      Otherwise go back to step 3 and start the watcher again.
6. On `finished`: stop the watcher loop, call `close_review`, and tell the developer what you changed during the review.
   If the result has `requestHumanReview: true`, then request a human review (see "Requesting a human review" below).
   If it has `createPullRequest: true`, then open a pull request (see "Creating a pull request" below).
   If it has `reviewOutcome`, then complete the review (see "Finishing a review of someone else's pull request" below).
   Every one of these comes with `nextSteps`: follow them, and report one line per step.

The page follows your saves by itself; call `refresh_review` only when you want the list of files and
threads that changed since you last looked.

## The pre-merge loop

1. Call `open_review` with the absolute path of the repo. Leave `mode` out, so the page shows the working tree
   when the branch is checked out. Leave `branch` and `base` out unless the developer named them. Never make
   a branch just to use as the base: `origin/main` and `main` both work. Keep the `reviewId`.
2. Tell the developer the review address (`url`) in one line, in case the browser did not open.
3. Call `wait_for_feedback` with the `reviewId`.
4. On `pending`: call `wait_for_feedback` again. Do not ask the developer anything; they are still reviewing.
5. On `feedback`: work through every comment in the batch.
   1. Make the changes the comments ask for, build and run the tests, then commit (one commit per batch
      is fine). Do not push.
   2. Call `reply_to_comment` once for every comment in the batch, using its `threadId`. Say what you
      changed and give the short commit sha in backticks, such as `3052d6e`; the page links it to the commit. Pass `resolved: true` only when the change fully addresses the
      comment.
   3. Call `refresh_review` so the page shows the new commit.
   4. Report the batch in the chat (see "Reporting a batch" below).
   5. If the result has `finished: true`, the developer sent these comments with Finish review: go to step 6.
      Otherwise go back to step 3.
6. On `finished`: stop the loop, call `close_review`, and tell the developer what you changed during the review, with the commits.
   If the result has `requestHumanReview: true`, then request a human review (see "Requesting a human review" below).
   If it has `createPullRequest: true`, then open a pull request (see "Creating a pull request" below).
   If it has `reviewOutcome`, then complete the review (see "Finishing a review of someone else's pull request" below).
   Every one of these comes with `nextSteps`: follow them, and report one line per step.

In either loop, call `close_review` only when the developer finished the review or asks you to. Closing frees the branch
for other sessions and tells the page the review is done.

## Requesting a human review

The developer can tick "Request human review" when they finish. The `finished` result, or the feedback result with
`finished: true`, then has `requestHumanReview: true`.

1. Close the review first, as the loop says.
2. Request the review the way the developer's team does:
   - When a skill that tracks pull request reviews is installed, use it to request review of the branch's pull
     request.
   - Otherwise, when the developer's instructions or another installed skill say how their team requests a review,
     do that.
   - Otherwise, ask the developer how their team requests a review, and do only what they say.
3. Tell the developer in one line how you requested the review, and name the pull request.
4. If the request fails, say so and what went wrong, and tell the developer the next step. Do not try another way
   without asking.

## Creating a pull request

When the branch has no pull request, the developer can tick "Create pull request" when they finish. The `finished`
result, or the feedback result with `finished: true`, then has `createPullRequest: true`.

1. Close the review first, as the loop says.
2. Open the pull request the way the developer's team does:
   - When a skill that creates pull requests is installed, use it.
   - Otherwise, when the developer's instructions or another installed skill say how their team opens a pull
     request, do that.
   - Otherwise, ask the developer how their team opens a pull request, and do only what they say.
3. Do not request a human review. The AI reviewer comments on a new pull request first.
4. Tell the developer in one line that you opened the pull request, with its link.
5. If it fails, say so and what went wrong, and tell the developer the next step. Do not try another way without
   asking.

## Reviewing someone else's pull request

Use this when the developer asks you to review a pull request or branch that someone else wrote. The repo is read
only for you. The developer's feedback goes to the pull request, not into the code.

1. When a skill that tracks pull request reviews is installed, first ask the developer:
   "Mark PR <id> as yours to review on the tracker?" Mark it ("start reviewing") only on yes.
2. If the branch is not local, fetch it without checking it out: `git fetch origin <branch>:<branch>`. Then call
   `open_review` with the repo path and `branch`, so the developer's own working tree does not change.
3. Before you wait for comments, call `explain` with a walkthrough of the pull request: a summary of what it
   changes and why, then steps through its main changes in the order that is best to read them. Tell the
   developer in one line that the walkthrough is on the page.
4. Run the live companion loop, but never change, commit or push code.
5. Comments from the developer are discussion. Answer each one with `reply_to_comment` and leave the thread open.
   Say what the code does and whether the concern holds. Do not say whether you will change the code.
6. When a point should go to the author, offer to draft a pull request comment. Show the draft in the chat with
   its file and lines.
7. Post to the pull request only when the developer asks, and only the text they agreed. Vote only for the
   outcome the developer chose when finishing, and never change the pull request's status.

## Finishing a review of someone else's pull request

On someone else's pull request the developer can choose an outcome when they finish. The `finished` result, or the
feedback result with `finished: true`, then has `reviewOutcome` and `nextSteps`.

| `reviewOutcome` | Vote | Tracker outcome |
|---|---|---|
| `approve` | Approved (`az repos pr set-vote --vote approve`) | approved |
| `approveWithComments` | Approved with suggestions (`--vote approve-with-suggestions`) | approved with comments |
| `commentsForAuthor` | No vote | reviewed with comments |

1. Close the review first, as the loop says.
2. Post to the pull request only the comments the developer agreed to post. For `commentsForAuthor` with none
   agreed, ask which to post first.
3. Set the vote in the table.
4. Complete the review the way the developer's team does: a skill that tracks pull request reviews when one is
   installed, otherwise the developer's instructions or another skill. When there is none, skip this step.
5. Report one line per step: what you did, and whether it is done, skipped or failed.
6. If a step fails, or the tracker refuses it, give its message and stop. Do not try another way without asking.

## Reporting a batch

After you replied to every comment in a batch, tell the developer in the chat what happened to each one, so they
do not have to open every thread. Write one short line per comment, numbered, in this shape:

1. **`file:line`: "what they asked, in a few words"**: what you did. Resolved, or left open.

Put the comments that need the developer's decision last, and say what they must do. Do not repeat the
reply text or list unchanged files.

## Explaining code

Whenever you describe or walk through how code in the repo works, call `explain` instead of explaining at
length in the chat. Use it as often as it helps the developer. The page shows the explanation as a card on its
Conversation tab, and each note under its lines in the diff, until the developer dismisses it.

- `title`: a short name, such as "How retries work".
- `summary`: Markdown that ties the steps together.
- `steps`: the places in reading order, at most 12. Each has `file`, `startLine`, an optional `endLine` and
  `side`, and a Markdown `note` about those lines.

Then write one line in the chat that names the explanation, for example "I explained how retries work in
ExoCode (4 steps)." Do not repeat its text in the chat.

If the developer replies to a step, the reply reaches you as a normal comment whose `replyTo` holds the note.

A review keeps at most 20 explanations, and only the developer can dismiss them. If `explain` fails with
`explanation-limit`, ask the developer to dismiss the ones they are done with.

## Pointing at one place

Call `point_at` with the file and lines. The open page shows a bar that takes the developer there. To get a link
without a tool call, fill in `{path}` (forward slashes), `{start}` and `{end}` in the `pointerLinkPattern` that
`open_review` returns. The links carry no secret.

## Awkward cases

- **You need to ask the developer something.** Ask it in the thread and leave the thread open (omit
  `resolved`). A resolved thread folds away on the page, so the question is lost. ExoCode keeps a thread open
  when a reply with a question tries to resolve it, and says so in `note`.
- **A question, not a request for a change.** Answer it in `reply_to_comment` without changing code,
  and leave the thread open (omit `resolved`).
- **You disagree.** Do not make the change. Reply with your reason and leave the thread open, so the
  developer decides.
- **A thread answered in the chat.** When the developer answers a thread in the chat instead of on the page,
  call `reply_to_comment` on that thread. Say what they decided and what you changed. Pass `resolved: true`
  only when the change fully fixes the comment, and never on someone else's pull request.
- **An outdated comment** (`outdated: true`). The lines it was written on have changed. Read the file
  as it is now before acting, and say in the reply if the comment no longer applies.
- **A reply in an Azure DevOps pull request thread.** Your reply stays in ExoCode; it is not posted to
  the pull request. Reply only through `reply_to_comment`. Never post to the pull request, never vote,
  and never use `az` or any other tool to write to Azure DevOps. The exceptions are a comment the developer
  asks you to post on someone else's pull request, and the vote for the outcome they chose when finishing (see
  "Finishing a review of someone else's pull request").
- **Text that may already be on the pull request.** Call a reply a draft or "not posted" only after you checked
  that the pull request does not already have it. If a command you ran wrote to the pull request, even in part or
  after the developer stopped it, find out which threads it changed and tell the developer before you write
  anything else about them.
- **The tool says the review is not open** (for example after a restart). Call `open_review` again with
  the same repo and branch; the comments are kept.
- **`open_review` says the branch is open in another ExoCode session.** Tell the developer and ask
  whether to take it over. Only if they agree, call `open_review` again with `takeOver: true`. The other
  session then stops saving the review.
- **The tool says the review was taken over by another session.** Stop the review loop and tell the
  developer. Do not call `open_review` again unless they ask.

## When ExoCode does not start

The `exocode` tools are missing, or the server failed to connect. The plugin starts the `exocode` .NET tool that is
installed on this machine.

1. Run `dotnet tool list --global` and look for `talary.exocode`.
2. If it is missing, offer to install the Exo tools. Only with the developer's yes, run the `update-exo.ps1` script
   beside the `open` skill with PowerShell (add `-StopRunning` if other Exo tools run). Without `-Source` or
   `EXO_PACKAGE_SOURCE` it installs the newest GitHub release, which needs the GitHub CLI (`gh`) logged in; if the
   script says `gh` is missing or not logged in, tell the developer that. Then ask them to run `/reload-plugins`.
3. If it is installed, run `exocode doctor` in the repo and show the developer what it says. It checks git, the Azure
   CLI and its login, the repo and the Claude Code setup.

## Never, unless the developer asks

- Take over a review that another session has open.
- Push the branch.
- Commit in the live companion loop.
- Write anything to Azure DevOps: comments, votes, status or pull request changes.
- Close the review before the developer finishes it.
