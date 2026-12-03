# exocode-local-review-server design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: The same review is found again

- Review state is saved as JSON in the `exocode` folder inside the repo's git folder, one file per branch, named from a slug of the branch name. Git never tracks the git folder, so the state never shows as a change.

## Requirement: Only the local developer can open a review

- The server listens only on the loopback address.
- Requests whose host is not `127.0.0.1` or `localhost` on the server's port are refused with 403. This blocks DNS rebinding pages.
- The review address carries the session token as a query parameter. The server sets it as an HttpOnly, SameSite=Strict cookie and redirects to the same address without it.
- Requests without the token (cookie, or the `X-Exo-Token` header, formerly `X-BranchView-Token`) get 401. Only the page shell, which holds no review data, is served without it.

## Requirement: Several servers in one browser

- The token cookie is named per tool and per port (`<tool>_token_<port>`), so each server's cookie sits beside the others in one browser.
- The display preferences cookie is shared by all Exo tools (it was BranchView's own).
