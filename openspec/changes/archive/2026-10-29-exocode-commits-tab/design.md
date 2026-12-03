# Design

## Server

- `GET /api/reviews/{id}/commits` runs `git log` over `mergeBase..head` (newest first, at most 200), with the first
  parent's diff for merges, and returns each commit's id, short id, subject, author, author date and file count. It
  also returns the uncommitted file count (working tree mode only) and the commit the developer last saw.
- `GET /api/reviews/{id}/commits/{sha}/files` returns the files of one commit, compared with its first parent (the
  empty tree for a root commit). `sha` must be one of the listed commits, so the page cannot read other history
  through it. `uncommitted` returns the working tree files compared with the branch tip: the base side is the blob at
  the tip, the head side is the blob the review already wrote for the working tree file.
- `PUT /api/reviews/{id}/commits/seen` saves the newest commit the developer saw in the review's saved state. The page
  reads the old value when the tab opens and then saves the new one, so the marks stay while the developer looks.
- The content route takes an optional `blob`. When it is not the blob of the review's own file at that path, the
  server reads that blob from the object store, after checking it exists. The page's content cache already keys by
  blob, so it passes the blob it wants.

## Page

- A `commits` panel beside Conversation and Pull Request. The list sits on the left; the chosen commit's files show
  on the right in the existing All changes view, so diffs, large files and binary files behave the same.
- Threads belong to the branch's latest code. In a commit view a file shows its threads only when the commit's
  version of the file is the review's version, so a thread never sits on the wrong line. The commit view is read
  only: new comments and viewed ticks stay on Changed Files.
- The address keeps `tab=commits` and `commit=<sha>` (or `commit=uncommitted`).
- The list loads again when the review's head or working tree version changes, which the live events already report.

## Alternatives

- Reading a commit's files through the content route by path only: it serves the branch's version, not the commit's,
  so the blob is needed.
- Marking "new" by date: a rebase keeps old author dates, so the last seen commit id is used instead.
