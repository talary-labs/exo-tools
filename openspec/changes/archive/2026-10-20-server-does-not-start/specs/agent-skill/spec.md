## ADDED Requirements

### Requirement: The skill covers a server that does not start

The skill SHALL tell the agent, when the branchview server does not start, to check whether the pinned version is on the feed and, when it is not, whether its release is still running or failed, and to tell the developer which. It SHALL tell the agent to offer the newest published version that is not a pre-release, start it only with the developer's yes, and warn that it is older and how to remove it.

#### Scenario: Release still running

- **GIVEN** a release merged a few minutes ago and its version is not on the feed yet
- **WHEN** the branchview server does not start
- **THEN** the skill tells the agent to say the release is being published and that a restart after it ends fixes it

#### Scenario: Release failed

- **GIVEN** the release run for the pinned version failed
- **WHEN** the branchview server does not start
- **THEN** the skill tells the agent to say the release failed and give the run's link

#### Scenario: Unblocking the developer

- **GIVEN** the pinned version is not on the feed and an older version is
- **WHEN** the developer agrees to use the older version
- **THEN** the skill tells the agent to start that version and warn that some described features may be missing
