## MODIFIED Requirements

### Requirement: Work carries on in a new session

ExoRelease and ExoInvestigate SHALL keep the work of each Claude session apart, on the engineer's machine and outside
any repo: its repos, watches, investigations and threads. A new Claude session SHALL start with no work, and the agent
SHALL hear only about its own session's work. A reload of the tools in the same session SHALL find its work again.
Work that belongs to a branch SHALL stay with the branch, as ExoCode reviews do. Only one process at a time SHALL
change a session's work.

#### Scenario: New session

- **GIVEN** a session watched a change in repo A and ended
- **WHEN** a new session opens ExoRelease
- **THEN** it shows no repo and no watch of its own, and lists the watch under "From earlier sessions"

#### Scenario: Reload in the same session

- **GIVEN** the session watches a change
- **WHEN** the tools restart in the same session
- **THEN** the watch, its follow-ups and its threads are there

#### Scenario: Two sessions at once

- **GIVEN** session 1 watches pull request 101 in repo A
- **WHEN** session 2 watches pull request 202 in repo A
- **THEN** each session's agent is told only about its own pull request

#### Scenario: Another session holds the work

- **GIVEN** another running process of the same Claude session has the tool open
- **WHEN** the agent opens the tool
- **THEN** the tool refuses and says another process holds it
- **AND** the agent asks the engineer before opening it again with take over

#### Scenario: Taken over

- **GIVEN** this session's tool was taken over by another process of the same session
- **WHEN** the tool notices
- **THEN** this session's page says it is closed and changes nothing more

## ADDED Requirements

### Requirement: Bring in work from an earlier session

The page SHALL list the watches and investigations that earlier sessions left, newest first, and the engineer SHALL be
able to bring one into this session. When the agent watches a change, or opens an investigation by its id, that an
earlier session left, the tool SHALL bring it in. Brought-in work SHALL keep its follow-ups and threads, and SHALL
leave the earlier session. Work that a running session holds SHALL stay there. Work of a session that has not changed
for 30 days SHALL be deleted.

#### Scenario: The agent watches the same change again

- **GIVEN** yesterday's session watched pull request 114066 with a follow-up "Close bug 256540"
- **WHEN** today's agent watches pull request 114066
- **THEN** the watch moves to today's session with that follow-up, and yesterday's session no longer has it

#### Scenario: The engineer brings one in

- **GIVEN** the Change tab lists a watch under "From earlier sessions"
- **WHEN** the engineer clicks Bring here
- **THEN** the watch opens in this session, with its repo

#### Scenario: The earlier session still runs

- **GIVEN** a running session watches pull request 101
- **WHEN** another session's agent watches pull request 101
- **THEN** that session gets a watch of its own, and the Bring here button for the running session's watch is off
