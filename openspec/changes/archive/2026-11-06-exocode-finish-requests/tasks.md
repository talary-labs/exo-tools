## 1. Server

- [x] 1.1 Keep the choices on the finish and its batch, and read older review files without them
- [x] 1.2 Take the choices from the finish request body; no body asks for nothing
- [x] 1.3 Return `requestHumanReview: true` and `createPullRequest: true` from `wait_for_feedback` and `get_review_status`
- [x] 1.4 Clear the choices when the review is reopened

## 2. Page

- [x] 2.1 Finish dialog with the drafts line, the checkbox, Finish and Cancel
- [x] 2.2 Show "Create pull request" when the branch has no pull request, and remember each tick on its own

## 3. Skill

- [x] 3.1 Request the review the team's way (a skill that tracks pull request reviews, when one is installed) after closing, in both loops
- [x] 3.2 Say so and give the next step when the skill is missing or fails
- [x] 3.3 Open the pull request the team's way (a skill that creates pull requests, when one is installed), without requesting a human review
