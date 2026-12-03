## MODIFIED Requirements

### Requirement: Finish ends the review loop

The system SHALL let the developer finish the review, and SHALL send every draft with the finish so the agent handles those comments first. A waiting agent SHALL be told that the review is finished. Sending a new batch after a finish SHALL undo the finish. The developer SHALL be able to reopen a finished review, which undoes the finish and withdraws a finish the agent has not received yet.

#### Scenario: Finishing

- **GIVEN** the agent is waiting for feedback
- **WHEN** the developer presses "Finish review" with no drafts
- **THEN** the agent is told that the review is finished
- **AND** the page shows that the review was finished at the current branch commit

#### Scenario: Finishing with drafts

- **GIVEN** two drafts that were not sent
- **WHEN** the developer presses "Finish review"
- **THEN** the page asks "Send 2 drafts and finish?"
- **AND** after confirming, both drafts are sent to the agent with the finish

#### Scenario: Sending after a finish

- **GIVEN** a finished review
- **WHEN** the developer sends a new batch
- **THEN** the review is no longer finished and the agent receives the batch the next time it waits

#### Scenario: Reopening a finished review

- **GIVEN** a review the developer finished, and an agent that did not receive the finish
- **WHEN** the developer presses "Reopen review"
- **THEN** the review is no longer finished
- **AND** the agent's next wait does not return finished
