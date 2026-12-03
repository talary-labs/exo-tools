## MODIFIED Requirements

### Requirement: The engineer can rerun and keep queries

The engineer SHALL be able to run a KQL query again from its card; the new result SHALL be a new card, and the agent
SHALL be told how the row count changed. The engineer or the agent SHALL be able to save a query against the service,
and the next investigation of that service SHALL offer it first, in any Claude session.

#### Scenario: Saved for the service

- **GIVEN** a query was saved for Contoso.Crews.Boarding
- **WHEN** a new investigation states that service in its scope
- **THEN** the agent gets the saved query back, and the overview lists it

#### Scenario: Saved in another session

- **GIVEN** a query was saved for Contoso.Crews.Boarding in another Claude session
- **WHEN** this session's investigation states that service in its scope
- **THEN** the agent gets that saved query back
