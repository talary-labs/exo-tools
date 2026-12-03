# Quick start and large diffs

## Why

- A developer who opens BranchView for the first time does not know that they drive it from the Claude chat, or which features it has.
- A long changed file, below the large file limit, can stall the page for many seconds when it opens.
- Long lines wrap in the diff, which makes code hard to read. Azure DevOps scrolls them sideways instead.
- An outside review of the branch found faults: a withdrawn reply to an explanation step hid the step for good, failed loads were not shown, and a base branch name could be read by git as an option.

## What changes

- A Quick start button in the page header opens a short guide: how to use BranchView from the Claude chat, the six main steps, and what the main page controls do.
- A diff of more than 2,000 lines waits for a Load diff click. The choice is kept while the page is open.
- Long diff lines scroll sideways in both layouts, and selected lines show their highlight in both.
- Deleting the draft of a step reply removes the reply and shows the step's note again.
- The page says when explanations fail to load. Opening an explanation focuses it once.
- The skill states that a review keeps at most 20 explanations and that only the developer dismisses them.
- A base branch name that git would read as an option is refused.
- A review that fails to open gives the branch back.

## Capabilities

- `review-page`: the Quick start guide, the large diff gate, sideways scrolling, load errors and explanation focus.
- `code-pointers`: withdrawing a step reply.
- `agent-skill`: the explanation limit.
- `branch-diff`: checked base branch names.
- `agent-review-tools`: a failed open gives the branch back.
