# Tasks

## 1. Merged outcome

- [x] 1.1 Add the merged outcome, its notice and its follow-up label; verify with a unit test that a completed watched pull request tells the agent once
- [x] 1.2 Offer "When the pull request merges" in the page's follow-up form

## 2. Notices reach the right session

- [x] 2.1 Add the opt-in notice filter to the platform; verify with a unit test
- [x] 2.2 Turn it on in ExoRelease and let a repo through when it is opened; verify that a new session gets old notices only after it opens their repo

## 3. Skill

- [x] 3.1 Add the merged notice, the work item done state and the check-status-first rule to the skill and the server's loop text

## 4. Checks

- [x] 4.1 Run the unit tests, the ExoRelease page tests and `openspec validate --specs`
