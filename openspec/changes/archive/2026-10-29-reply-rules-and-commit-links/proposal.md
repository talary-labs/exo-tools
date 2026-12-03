# Proposal

## Why

Twice the agent asked the engineer a question in an ExoCode thread and resolved the thread in the same reply. A
resolved thread folds away, so the engineer never saw the question. A rule in the skill was not enough: the agent
broke it. And when the engineer reads Done, they want to see the change the agent made, not only its words.

## What Changes

- A reply that asks the engineer something cannot resolve its thread, in every Exo tool. The agent is told why.
- In ExoCode, a commit id in a comment, such as "Done in `3052d6e`", links to that commit on the Commits tab.
- The ExoCode skill tells the agent to keep a thread open when it asks something, and to name the commit it made.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exo-conversation`: a reply that asks something keeps its thread open.
- `exocode-review-page`: commit ids link to the commit.

## Impact

- `Exo.Platform` reply tool and ExoCode's reply tool; the shared rich text part; ExoCode's review page; the code skill.
