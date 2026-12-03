## ADDED Requirements

### Requirement: The skill's command is short

The plugin's skill command SHALL be `/branchview:review`. A copy of the skill written by `branchview skill --install` SHALL be named `branchview-review`, so it does not take the name of a Claude Code command.

#### Scenario: Plugin command

- **GIVEN** the branchview plugin is installed
- **WHEN** the developer types `/` in Claude Code
- **THEN** the skill is listed as `/branchview:review`

#### Scenario: Installed copy

- **WHEN** the developer runs `branchview skill --install`
- **THEN** the skill is written to `~/.claude/skills/branchview-review` and is named `branchview-review`
