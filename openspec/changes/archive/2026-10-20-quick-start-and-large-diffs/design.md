# Design

## Quick start

A header button, marked with a `?` circle, opens a modal dialog. The dialog shares its focus handling with the keyboard shortcut list, so focus stays inside it and returns to the button when it closes. It lists six numbered steps, then "Around the page": a picture of each main control (Working tree, Committed, Whole Repo, Comments, Pull Request, `?`) drawn like the control but not clickable, with one line on what it does.

## Large diffs

The page counts the lines of both sides once the content arrives. When the longer side has more than 2,000 lines, the file shows "Large diff (N lines)" and a Load diff button in place of the diff, before the diff is built. The All changes view uses the same file view, so it gets the same gate. A click is remembered for that review and file until the page reloads. Files over the existing large file limit (1 MB or 5,000 lines) keep their Load file step first.

## Sideways scrolling

The diff no longer wraps lines. In the side by side layout each side is its own table that scrolls sideways, and both sides scroll together; line numbers and threads stay in place. Wrapping did not make the side by side layout faster: a 3,000 line file with 200 threads stalled for about 20 seconds without wrapping and 25 seconds with it. The large diff gate is the answer to that stall.

Without wrapping, the side of a row is marked on the row rather than on its cells, so the line highlight matches either form.

## Fixes from the outside review

- Deleting a step reply's last developer comment removes its thread and clears the step's thread id under the review lock, then tells the page the explanations changed.
- The page reports a failed explanations load, except a 404, and clears the message on the next good load. Focus on an opened explanation clears once the card is on screen.
- A base branch name that is empty or starts with `-` after its prefixes are removed is refused. `git fetch` puts `--` before the remote, and pull request commit fetches pass only hex commit ids.
- Opening a new review runs in one guarded step: on failure the branch claim it took is released and the review is disposed.
