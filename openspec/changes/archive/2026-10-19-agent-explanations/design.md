# Design

## Storage

An explanation is saved in the review state file, next to the threads, so it survives a restart of BranchView and a new agent session. It holds an id (`x_` and random hex), a title, a summary, the time it was made, and its steps. Each step keeps the file, the side, the lines, the code on those lines and the blob they were read from at the time of explaining. A step answered by the developer keeps the id of the thread its reply started, so the diff shows the thread instead of the note.

A step is never moved in the saved state. Each time the page asks for the explanations, every step is mapped from its saved blob to the content the review shows now, with the same line mapping the threads use. When the code on the lines changed, or the file is gone from that side, the step keeps its saved lines and is marked "lines changed". Working tree content is written to the object store when it is read, so a saved blob can always be read later.

Limits: 20 explanations per review, 12 steps per explanation, 120 characters for the title, 4,000 for the summary and 1,000 for each note. A request over a limit, or with a file or lines that are not in the review, is refused with a message saying which.

## Tools

- `explain(reviewId, title, summary, steps)` saves the explanation, tells the open page, and returns its id, `pageOpen`, and a pointer link for each step.
- `point_at(reviewId, file, startLine, endLine?, side?)` loses its note. It tells the open page about the lines and returns the link and `pageOpen`.
- `open_review` also returns `pageOpen`.

`pageOpen` is true when a review page listens to the review's live events. It is the same count that decides whether `open_review` opens the browser.

## Live events

- `explanations-updated` is sent when an explanation is made or dismissed, or a step is answered.
- `agent-pointed` carries either the lines (`kind: "lines"`, file, side, startLine, endLine) or the explanation (`kind: "explanation"`, explanationId, title). The page keeps the last one as a bar until the developer picks Show or Open, or closes it.

## Replying to a step

`POST /api/reviews/{id}/explanations/{explanationId}/steps/{index}/reply` with the draft body creates a BranchView thread on the step's current lines. Its first comment is the step's note, written by the agent and already sent; the second is the developer's draft. The agent then receives the draft with the note as the comment it replies to, as it does for any reply. A step whose lines changed cannot be answered, because the note no longer matches the code.

## Dismissing

`DELETE /api/reviews/{id}/explanations/{explanationId}` removes the explanation and sends `explanations-updated`. Threads started from its steps stay, as they are normal threads.

## Removing notes

The note store, the notes routes, the `notes-updated` event, the note card and the Notes section go. A pointer link with an old `note=` parameter still opens its lines; the parameter is ignored.

## Alternatives

- Keeping notes next to explanations: two ways to put agent text next to code, where one is enough.
- Moving the page to the pointed lines at once: the page would jump while the developer reads or types.
- Reusing an open tab from a clicked link: a link from the terminal always opens a new tab, so the old tab could only be reached by opening and closing a second one, which flickers.
