## 1. Server

- [x] 1.1 Find out whether the pull request was opened by the signed-in user, and send it to the page
- [x] 1.2 Keep the review outcome on the finish and its batch, read older review files without it, and clear it on reopen
- [x] 1.3 Take the outcome from the finish request body, and refuse it with a human review or pull request request
- [x] 1.4 Return `reviewOutcome` and `nextSteps` from `wait_for_feedback` and `get_review_status`

## 2. Page

- [x] 2.1 Offer the three outcomes on someone else's pull request, none chosen at the start, with a way to clear the choice
- [x] 2.2 Say in the dialog what the agent will write to the pull request for the chosen outcome

## 3. Skill

- [x] 3.1 Post the agreed comments, set the matching vote and complete the review with the team's review skill, in that order
- [x] 3.2 Report one line per step, and stop on a refusal with the message
- [x] 3.3 Ask whether to mark the pull request as the developer's on the tracker before opening someone else's pull request
