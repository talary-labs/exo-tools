# exocode-code-pointers design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Pointer links

- A pointer link carries the file, side and lines in the address itself, so nothing is stored on the server for it.
- The link never carries the session token. The link works in a browser that already opened the review address with its token (scenario "Plain link").

## Requirement: Explanation limits

- "Not part of the branch" means a file that git does not track on the branch.
