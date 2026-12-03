# Conversation full threads

## Why

- The Conversation tab shows only the last comment of each thread, as plain text. To edit or delete a draft, reply or resolve, the developer must open the file and find the thread in the diff.

## What changes

- Each thread on the Conversation tab shows in full, boxed as in the diff, with the same Edit, Delete, Reply and Resolve controls.
- The file and lines above each thread still open its lines.
- A thread that holds only drafts shows no Reply or Resolve, here and in the diff: there is nothing to answer until it is sent.

## Capabilities

- `review-page`: the Conversation tab.
- `review-comments`: no Reply or Resolve on a thread of drafts only.
