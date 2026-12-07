# exocode-review-page design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: File filter

- The word-start matching is the JetBrains "CamelHumps" style of matching.

## Requirement: Find in files

- `GET /api/reviews/{id}/search?text=` runs `git grep -I -i -F -c`: on the branch tip in a committed review, on the
  working tree (`--untracked --exclude-standard`) in a working tree review. It keeps only paths in the review's tree and
  answers with at most 1000 files and their matching line counts, in path order.
- The page waits 300 ms after the last key before it searches, and drops answers for older text.

## Requirement: Large branches stay quick

- The 2 second budget is measured from the moment the server has the list of changed files, not from when git starts listing them.

## Requirement: Opening the page from a pointer

- "Has not opened the review link the agent gave since ExoCode started" means the browser holds no session token cookie for this server. Pointer links carry no token, so the page cannot load review data until the developer opens the review address that carries the token.

## Requirement: Remembered page settings

- The theme, diff layout, file list width, hidden file list and centre split position are kept in a preferences cookie that is shared by all Exo tools.
- The cookie is not tied to the server's port, so the settings survive a restart on a new port.
- "The browser blocks the page from storing settings" means the preferences cookie cannot be written.

## Requirement: Explanation load errors are shown

- "ExoCode fails to return the explanations" means the server answers the page's request for the explanations with an error.

## Requirement: Large diffs wait for a click

- Above the 2,000 line limit the page neither computes the diff nor renders it until the developer clicks Load diff.
- The header's drop-down reads `GET /api/reviews`: every review the process serves, with repo name, branch, base, the
  linked worktree's folder (when the git folder is under `.git/worktrees/`), closed and a level (needs-you while the
  agent waits on it or a thread waits for the developer, done once finished or closed, else in-progress). The page
  loads it again on its own review's changes and every 30 seconds. Picking a review loads `/reviews/<id>`, asking first
  when a comment box holds unsaved text.
- `GET /api/reviews/{id}` carries `waitingBatchId`, the oldest sent batch the agent has not taken, so a reloaded page
  still says "Sent, not taken yet".
- The agent counts as waiting while `FeedbackWaiter.WaitAsync` or `PeekAsync` (the watch command) runs, through the
  platform's `AgentPresence`, with a 5 second grace after a check that handed nothing over.

## Commits tab

- `GET /api/reviews/{id}/commits` lists `mergeBase..head` with `git log --diff-merges=first-parent --shortstat`, at
  most 200, with the uncommitted file count (working tree mode only) and the saved `commitsSeen`.
- `GET /api/reviews/{id}/commits/{sha}/files` gives one commit's files against its first parent (the empty tree for a
  root commit); `sha` must be one of the listed commits. `uncommitted` gives the working tree files against the
  branch tip.
- `PUT /api/reviews/{id}/commits/seen` saves the newest commit seen. The page keeps the value it read when the tab
  opened, so the New marks stay while the developer looks.
- The content route takes `blob`; a blob that is not the review's own for that path is read from the object store
  after a `cat-file --batch-check`. The page always passes the blob its content cache keys by.
- The address keeps `tab=commits` and `commit=<sha>` or `commit=uncommitted`. Threads show in a commit view only for
  head-side threads on files whose commit blob is the review's head blob; the view is read only.

## Requirement: Images shown as pictures

- `GET /api/reviews/{id}/image?path=&side=&blob=` sends the blob's bytes with the media type of its extension. It finds
  the blob as `/content` does, so commit views and working-tree blobs work the same way.
- The page shows each side with `<img>`, which never runs an SVG's scripts or loads what it links to. The token cookie
  is same-site and same-origin, so `<img>` sends it without a header.
- An SVG opened on its own in a tab would run its scripts with the page's origin and could call the API. The route
  therefore sends `Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; sandbox` and
  `X-Content-Type-Options: nosniff`, so such a tab runs nothing and the browser never guesses another type.
- Images over 10 MB answer 404 and show "Could not show this image."

## Requirement: Long lines can wrap

- The choice is `wrapLines` in the preferences cookie, shared on the page through `useWrapLines`.
- A wrapped side by side diff is one table in the diff library, with no scrolling sides and no centre line element. The
  sides' shares go on its two code columns as percentages from `--split-base`; a share that mixes a percentage and a
  length is ignored on a table column.
- `styles.css` overrides the library's `word-break: break-all`, so wrapped lines break between words.

## Requirement: Comments in the Markdown preview

- `MarkdownPreview.tsx` gives `RichText` a rehype plugin that marks each `h1` to `h6`, `p`, `li`, `pre` and `tr` with
  its source lines. A piece that starts on the line of the piece around it, such as the paragraph of a list item, is
  left to the outer one.
- A piece owns its lines and the lines after it up to the next piece, so every branch line belongs to one piece.
- A table clips what is outside it, so a row's comment control has a cell of its own.
