# Short skill command

## Why

- The plugin's slash command reads `/branchview:branchview-review`, which says "branchview" twice.

## What changes

- The command becomes `/branchview:review`. A skill written with `branchview skill --install` keeps the name `branchview-review`, so it never takes the name of the `/review` command that Claude Code has.

## Capabilities

- `agent-skill`: the name of the skill's command.
