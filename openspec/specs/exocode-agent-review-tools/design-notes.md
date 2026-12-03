# exocode-agent-review-tools design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Agent connection

- The agent tools are served over the Model Context Protocol (MCP) on standard input and output.
- Standard output carries only protocol messages. Every log line (git, browser start, web server request logs) goes to standard error.
- The review web server (Kestrel) is started lazily, on the first `open_review`, so no port is listening until then.
- When the MCP client closes standard input, the process exits and the web server stops with it.

## Requirement: Wait for feedback

- Progress while waiting is sent as MCP progress notifications, only when the call carries a progress token.

## Requirement: Opening a review for a live session

- The agent instructions mentioned here are delivered as the MCP server instructions in the initialize response.

## Requirement: Guidance on pointing

- Delivered as part of the MCP server instructions.

## Requirement: Showing code by default

- Delivered as part of the MCP server instructions.

## Requirement: Unknown review

- Review ids live in the memory of the tool process, so an id from before a restart is not known.

## Requirement: The finish says whether to request a human review or open a pull request

- The page posts `{ "requestHumanReview": true }` or `{ "createPullRequest": true }` to `/finish`; no body asks for nothing. A body with both is refused with `invalid-finish`.
- The choices are saved on the finish and on its batch, and left out of the review file when false, so older files read as no request.
- The page remembers each tick in the shared prefs cookie.

## Requirement: The finish carries the review outcome

- The page posts `{ "outcome": "approve" | "approveWithComments" | "commentsForAuthor" }` to `/finish`. More than one of `requestHumanReview`, `createPullRequest` and `outcome` is refused with `invalid-finish`, and so is an unknown outcome.
- The outcome is saved as `outcome` on the finish and its batch, and left out when null, so older files read as no outcome. It is not remembered in the prefs cookie.
- Whether the pull request is the developer's comes from comparing `createdBy.id` of the pull request with `authenticatedUser.id` from `{organization}/_apis/connectionData`, a GET. The id is read once per organization per process. When it cannot be read, `createdByMe` is left out and the page treats the pull request as the developer's.

## Requirement: The finish says the next steps

- `nextSteps` is built by `FinishNextSteps` from the stored choices, so `wait_for_feedback` and `get_review_status` give the same text.
- ExoCode itself never votes or calls the tracker; the agent does, with `az repos pr set-vote` and the team's skill.
