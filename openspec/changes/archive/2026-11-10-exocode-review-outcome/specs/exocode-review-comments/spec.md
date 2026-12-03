## MODIFIED Requirements

### Requirement: Finish ends the review loop

The system SHALL let the developer finish the review, and SHALL send every draft with the finish so the agent handles those comments first. Pressing "Finish review" SHALL open a dialog that says what will happen, how many drafts are sent with the finish, and offers a "Request human review" checkbox, or a "Create pull request" checkbox when the branch has no pull request, with Finish and Cancel. Each checkbox SHALL remember its own last choice. When the pull request was opened by someone other than the signed-in Azure DevOps user, the dialog SHALL offer a review outcome in place of the checkbox: "I approve", "I approve with comments" or "I have comments for the author". No outcome SHALL be chosen when the dialog opens, the developer SHALL be able to clear a chosen outcome, and the dialog SHALL say what the agent writes to the pull request for the chosen outcome. When ExoCode cannot tell who opened the pull request, the dialog SHALL treat it as the developer's own. A waiting agent SHALL be told that the review is finished, and whether the developer asked for a human review, a new pull request or a review outcome. Sending a new batch after a finish SHALL undo the finish. The developer SHALL be able to reopen a finished review, which undoes the finish and its requests and withdraws a finish the agent has not received yet.

#### Scenario: Finishing

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer presses "Finish review" with no drafts, then Finish in the dialog
- **THEN** the agent is told that the review is finished
- **AND** the page shows that the review was finished at the current branch commit

#### Scenario: Finishing with drafts

- **GIVEN** two drafts that were not sent
- **WHEN** the developer presses "Finish review"
- **THEN** the dialog says "2 drafts will be sent with it."
- **AND** after Finish, both drafts are sent to the agent with the finish

#### Scenario: Cancelling the finish

- **GIVEN** the finish dialog is open
- **WHEN** the developer presses Cancel or Escape
- **THEN** the dialog closes and the review is not finished

#### Scenario: Requesting a human review

- **GIVEN** the branch has a pull request the developer opened
- **WHEN** the developer ticks "Request human review" and presses Finish
- **THEN** the agent is told that the developer asked for a human review

#### Scenario: Choice remembered

- **GIVEN** the developer ticked "Request human review" the last time they finished a review
- **WHEN** they open the finish dialog again, in any review
- **THEN** the checkbox is ticked
- **AND** the first time the developer opens the dialog it is not ticked

#### Scenario: No pull request

- **GIVEN** the branch has no pull request
- **WHEN** the developer opens the finish dialog
- **THEN** the checkbox reads "Create pull request", with a hint that the agent opens a pull request for the branch after closing the review
- **AND** it is not ticked the first time

#### Scenario: Creating a pull request

- **GIVEN** the branch has no pull request
- **WHEN** the developer ticks "Create pull request" and presses Finish
- **THEN** the agent is told that the developer asked for a pull request, and not for a human review

#### Scenario: Each choice remembered on its own

- **GIVEN** the developer ticked "Create pull request" on a branch without a pull request
- **WHEN** they open the finish dialog on a branch with a pull request
- **THEN** "Request human review" shows its own last choice

#### Scenario: Someone else's pull request

- **GIVEN** the pull request was opened by a colleague
- **WHEN** the developer opens the finish dialog
- **THEN** the dialog offers "I approve", "I approve with comments" and "I have comments for the author", with none chosen
- **AND** it has no "Request human review" checkbox

#### Scenario: Giving an outcome

- **GIVEN** the finish dialog on a colleague's pull request
- **WHEN** the developer chooses "I approve with comments" and presses Finish
- **THEN** the dialog said that the agent posts the agreed comments, votes "Approved with suggestions" and completes the review on the team's tracker
- **AND** the agent is told that the developer approves with comments

#### Scenario: Clearing the outcome

- **GIVEN** the developer chose an outcome in the finish dialog
- **WHEN** they clear it and press Finish
- **THEN** the agent is told only that the review is finished

#### Scenario: Outcome not remembered

- **GIVEN** the developer chose "I approve" the last time they finished a review of a colleague's pull request
- **WHEN** they open the finish dialog on another colleague's pull request
- **THEN** no outcome is chosen

#### Scenario: Author not known

- **GIVEN** ExoCode cannot tell who the signed-in Azure DevOps user is
- **WHEN** the developer opens the finish dialog on a branch with a pull request
- **THEN** the dialog offers "Request human review"

#### Scenario: Sending after a finish

- **GIVEN** a finished review
- **WHEN** the developer sends a new batch
- **THEN** the review is no longer finished and the agent receives the batch the next time it waits

#### Scenario: Reopening a finished review

- **GIVEN** a review the developer finished with a human review request, and an agent that did not receive the finish
- **WHEN** the developer presses "Reopen review"
- **THEN** the review is no longer finished and no human review is requested
- **AND** the agent's next wait does not return finished
