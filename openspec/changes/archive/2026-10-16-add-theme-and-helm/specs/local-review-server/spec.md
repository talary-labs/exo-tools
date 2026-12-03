## ADDED Requirements

### Requirement: Several servers in one browser

The tool SHALL let one browser use review pages from several running servers at the same time, for example one per Claude Code session. Signing in to one server SHALL NOT sign the browser out of another.

#### Scenario: Two sessions open reviews

- **GIVEN** two Claude Code sessions each run their own server and the browser shows a review page from each
- **WHEN** the developer opens the second review's address after the first
- **THEN** both pages keep loading review data, comments and live updates
