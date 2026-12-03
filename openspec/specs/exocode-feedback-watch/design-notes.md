# exocode-feedback-watch design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Only the local user can find the server

- The connection details are a per-branch session file (`<branch slug>.server.json`) in the `exocode` folder inside the repo's git folder. It holds the server's process id, port, secret token, review id and start time.
- On macOS and Linux the file is created readable and writable only by the current user. On Windows it takes the git folder's permissions.
- A stale file is detected by checking that the process id is still running and did not start after the file was written (a reused process id).
