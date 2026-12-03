# exocode-agent-skill Specification

## Purpose
Teaches the agent how to run an ExoCode review with the developer, so it opens the review, waits for the developer, answers every comment, shows code in ExoCode, and closes the review once the developer finishes it.

## Requirements

### Requirement: The skill describes the review loop

The `exocode` plugin SHALL contain a Claude Code skill that tells the agent to: open the review, wait for feedback, fix and commit for each batch, reply to every comment in the batch, refresh the review, wait again, and, once the developer finished the review, close it and report.

#### Scenario: Batch of comments

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns a batch of three comments
- **THEN** the skill tells it to fix and commit, reply to each of the three threads, refresh the review and wait again

#### Scenario: Finished

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished, or a batch marked `finished: true` after the agent replied to it
- **THEN** the skill tells it to stop the loop, close the review and report to the developer

#### Scenario: Pending

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns pending
- **THEN** the skill tells it to wait again without asking the developer

### Requirement: The skill covers the awkward cases

The skill SHALL tell the agent what to do when a comment asks a question rather than for a change, when a comment is outdated, when a comment comes from an Azure DevOps thread, and when it disagrees with a comment.

#### Scenario: Question

- **WHEN** a comment asks a question
- **THEN** the skill tells the agent to answer in a reply without changing code, and to leave the thread open

#### Scenario: Azure DevOps thread

- **WHEN** a comment is a reply to an Azure DevOps thread
- **THEN** the skill tells the agent that its reply stays in ExoCode and that it must not post to the pull request

### Requirement: Print the skill

The `exocode skill` command SHALL print the skill exactly as shipped, so it can be saved into the agent's skill folder.

#### Scenario: Printing

- **WHEN** the developer runs `exocode skill`
- **THEN** the command prints the skill text and nothing else, so the output can be saved straight into a skill file

#### Scenario: Same text as the repo

- **WHEN** the printed text is compared with the skill in the plugin
- **THEN** they are identical

### Requirement: The agent connection states the loop

The instructions ExoCode gives the agent when it connects SHALL state a short form of the review loop, so an agent without the skill still learns the loop.

#### Scenario: Agent without the skill

- **WHEN** an agent connects to `exocode`
- **THEN** the instructions ExoCode gives it name the tools in loop order and say to close the review and stop once the developer finished it

### Requirement: The agent reports each comment's outcome in the chat

The skill and the instructions ExoCode gives the agent when it connects SHALL tell the agent, after it handled a batch, to give the developer in the chat one short line per comment: what the comment asked, what the agent did, and whether the thread is resolved or waits for the developer. Comments that need the developer's decision SHALL come last, with what the developer must do.

#### Scenario: Batch of three comments

- **GIVEN** the agent fixed two comments and asked a question on the third
- **WHEN** it has replied to the three threads
- **THEN** it writes three short lines in the chat, one per comment, with the two fixes marked resolved
- **AND** the line for the question says what the developer must decide

### Requirement: The skill tells the agent how to explain code

The skill SHALL tell the agent to explain code with an explanation whenever it describes or walks through code in a repo with a review open, as often as that helps, instead of explaining at length in the chat. It SHALL say how to give the title, summary and steps, to point at a single place with a pointer, to name lines as plain text when a page is open and as links when none is, and to mention each explanation in one chat line.

#### Scenario: Developer asks how a feature works

- **GIVEN** a review of the repo is open in ExoCode
- **WHEN** the developer asks the agent how retries work
- **THEN** the skill tells the agent to explain it with an explanation of steps on the code
- **AND** to write one short line in the chat naming the explanation

#### Scenario: Naming lines with a page open

- **GIVEN** the review page is open
- **WHEN** the agent names lines in the chat
- **THEN** the skill tells it to write plain `path:start-end` text with no link

### Requirement: The skill states the explanation limit

The skill SHALL tell the agent that a review keeps at most 20 explanations, that only the developer can dismiss them, and to ask the developer to dismiss the ones they are done with when the limit is reached.

#### Scenario: Limit reached

- **GIVEN** a review holds 20 explanations
- **WHEN** the agent's next explanation is refused for the limit
- **THEN** the skill tells the agent to ask the developer to dismiss explanations they are done with

### Requirement: The skill covers someone else's pull request

The skill and the instructions ExoCode gives the agent when it connects SHALL tell the agent that, when the developer reviews a pull request or branch someone else wrote, the repo is read only: the agent shows the branch without checking it out, never changes, commits or pushes code, answers comments as discussion and leaves them open. Before it waits for comments, the agent SHALL put a walkthrough of the pull request on the page: a summary of what it changes and why, then steps through its main changes in reading order. It SHALL post to the pull request only the comments the developer asks it to post, and SHALL vote only for the review outcome the developer chose when finishing.

#### Scenario: A walkthrough first

- **GIVEN** the developer asks the agent to review a colleague's pull request in ExoCode
- **WHEN** the agent opens the review
- **THEN** the skill tells the agent to explain the pull request on the page, summary first, before it waits for comments

#### Scenario: A comment on a colleague's pull request

- **GIVEN** the developer reviews a colleague's pull request in ExoCode
- **WHEN** the developer sends a comment that questions a line
- **THEN** the skill tells the agent to answer the question without changing code and to leave the thread open

#### Scenario: Posting feedback

- **GIVEN** the developer reviews a colleague's pull request in ExoCode
- **WHEN** the developer asks the agent to post a point to the pull request
- **THEN** the skill tells the agent to post only the text the developer agreed, and not to vote

### Requirement: The skill covers a tool that does not start

The skill SHALL tell the agent, when the exocode tool does not start for the agent, to check whether the pinned version is on the feed and, when it is not, whether its release is still running or failed, and to tell the developer which. It SHALL tell the agent to offer the newest published version that is not a pre-release, start it only with the developer's yes, and warn that it is older and how to remove it.

#### Scenario: Release still running

- **GIVEN** a release merged a few minutes ago and its version is not on the feed yet
- **WHEN** the exocode tool does not start for the agent
- **THEN** the skill tells the agent to say the release is being published and that a restart after it ends fixes it

#### Scenario: Release failed

- **GIVEN** the release run for the pinned version failed
- **WHEN** the exocode tool does not start for the agent
- **THEN** the skill tells the agent to say the release failed and give the run's link

#### Scenario: Unblocking the developer

- **GIVEN** the pinned version is not on the feed and an older version is
- **WHEN** the developer agrees to use the older version
- **THEN** the skill tells the agent to start that version and warn that some described features may be missing

### Requirement: The skill's command is short

The plugin's skill command SHALL be `/exo:code`. A copy of the skill written by `exocode skill --install` SHALL be named `exocode-review`, so it does not take the name of a Claude Code command.

#### Scenario: Plugin command

- **GIVEN** the exo plugin is installed
- **WHEN** the developer types `/` in Claude Code
- **THEN** the skill is listed as `/exo:code`

#### Scenario: Installed copy

- **WHEN** the developer runs `exocode skill --install`
- **THEN** the skill is written to `~/.claude/skills/exocode-review` and is named `exocode-review`

### Requirement: The agent checks the pull request before saying not posted

The skill SHALL tell the agent to call a reply a draft or "not posted" only after it checked that the pull request does not already have it. When a command the agent ran wrote to the pull request, even in part or after the developer stopped it, the skill SHALL tell the agent to find out which threads it changed and tell the developer.

#### Scenario: Command stopped part way

- **GIVEN** a command the agent ran posted replies to some pull request threads before the developer stopped it
- **WHEN** the agent writes about those threads
- **THEN** the agent tells the developer which threads the command changed
- **AND** the agent does not call those replies "not posted"

### Requirement: Threads answered in the chat get a reply

The skill SHALL tell the agent that when the developer answers a thread in the chat instead of on the page, the agent replies in that thread with the decision and what it changed. The agent SHALL resolve the thread only when the change fully fixes the comment, and SHALL NOT resolve it on someone else's pull request.

#### Scenario: Answer in the chat

- **GIVEN** the agent asked a question in a thread
- **WHEN** the developer answers it in the chat and the agent makes the change
- **THEN** the agent replies in the thread with the decision and the change
- **AND** the thread is resolved when the change fully fixes the comment

#### Scenario: Someone else's pull request

- **GIVEN** the developer is reviewing someone else's pull request
- **WHEN** the developer answers a thread in the chat
- **THEN** the agent replies in the thread and leaves it open

### Requirement: The skill requests a human review when asked

The skill SHALL tell the agent, in both review loops, that when the finish carries `requestHumanReview: true` it closes the review, then requests a human review of the branch's pull request the way the developer's team does, and tells the developer how. The agent SHALL use a skill that tracks pull request reviews, when one is installed, otherwise the way the developer's instructions or another installed skill give, otherwise SHALL ask the developer.

#### Scenario: Human review requested

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished with `requestHumanReview: true`
- **THEN** the agent closes the review, requests the review with a skill that tracks pull request reviews, when one is installed and tells the developer

#### Scenario: No known way to request a review

- **GIVEN** no skill that tracks pull request reviews is installed and nothing in the developer's instructions or skills says how their team requests a review
- **WHEN** the finish asks for a human review
- **THEN** the agent asks the developer how their team requests a review and does only what they say

### Requirement: The skill opens a pull request when asked

The skill SHALL tell the agent, in both review loops, that when the finish carries `createPullRequest: true` it closes the review, then opens a pull request for the branch the way the developer's team does, and tells the developer in one line with its link. The agent SHALL use a skill that creates pull requests, when one is installed, otherwise the way the developer's instructions or another installed skill give, otherwise SHALL ask the developer.

#### Scenario: Pull request requested

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished with `createPullRequest: true`
- **THEN** the agent closes the review, opens the pull request with a skill that creates pull requests, when one is installed, and gives the developer its link
- **AND** it does not request a human review

### Requirement: A new pull request gets no human review request

When the finish carries `createPullRequest: true`, the skill SHALL tell the agent not to request a human review of the new pull request, because the AI reviewer comments on it first.

#### Scenario: Pull request opened

- **GIVEN** the finish asked for a pull request
- **WHEN** the agent has opened it
- **THEN** it does not request a human review

### Requirement: A failed request after the finish is reported

When requesting the human review or opening the pull request fails, the skill SHALL tell the agent to say so and what went wrong, give the developer the next step, and SHALL NOT try another way without asking.

#### Scenario: The pull request cannot be opened

- **GIVEN** the finish asked for a pull request
- **WHEN** opening it fails
- **THEN** the agent tells the developer what went wrong and the next step
- **AND** it does not try another way without asking

### Requirement: The skill completes the review with the chosen outcome

The skill and the instructions ExoCode gives the agent SHALL tell the agent that, when the finish carries `reviewOutcome`, it closes the review, then in this order: posts only the comments the developer agreed to post, sets the vote that matches the outcome, and completes the review the way the developer's team does. For the last step the agent SHALL use a skill that tracks pull request reviews, when one is installed, otherwise the developer's instructions or another skill, otherwise skip it.

#### Scenario: Approval

- **GIVEN** the agent follows the skill
- **WHEN** waiting returns finished with `reviewOutcome: "approve"`
- **THEN** the agent closes the review, posts the agreed comments, votes Approved and completes the review with a skill that tracks pull request reviews, when one is installed

### Requirement: Comments for the author need comments

When the finish carries `reviewOutcome: "commentsForAuthor"` and the developer agreed no comments to post, the skill SHALL tell the agent to ask which comments to post before it completes the review.

#### Scenario: Comments for the author with none agreed

- **GIVEN** the finish carries `reviewOutcome: "commentsForAuthor"`
- **WHEN** the developer agreed no comments to post
- **THEN** the agent asks the developer which comments to post before it completes the review

### Requirement: The agent reports each step after the finish

After it acts on `requestHumanReview`, `createPullRequest` or `reviewOutcome`, the skill SHALL tell the agent to report one line per step: what it did, and whether the step is done, skipped or failed. When a step fails or the team's tracker refuses it, the agent SHALL give the message, stop, and SHALL NOT try another way without asking.

#### Scenario: The tracker refuses the outcome

- **GIVEN** the agent posted the comments and set the vote
- **WHEN** the team's tracker refuses to complete the review
- **THEN** the agent reports the first two steps as done, gives the tracker's message and stops

### Requirement: The agent offers to mark the review on the tracker

Before it opens someone else's pull request in ExoCode, the skill SHALL tell the agent to ask the developer whether to mark the pull request as being reviewed by them on the team's tracker, when a skill that does this is installed. The agent SHALL mark it only when the developer says yes.

#### Scenario: Marking the review

- **GIVEN** a skill that tracks pull request reviews is installed
- **WHEN** the developer asks the agent to review a colleague's pull request in ExoCode
- **THEN** the agent asks whether to mark the pull request as theirs on the tracker before it opens the review
- **AND** marks it only on yes

#### Scenario: No tracker

- **GIVEN** no skill that tracks reviews is installed
- **WHEN** the developer asks the agent to review a colleague's pull request
- **THEN** the agent opens the review without asking
