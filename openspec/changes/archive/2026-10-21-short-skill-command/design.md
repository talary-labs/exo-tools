# Design

Claude Code names a plugin skill's command `/<plugin>:<name>`. The name is the `name` field of the skill's frontmatter, or the skill's folder name when the field is missing.

- The plugin's skill folder is renamed from `skills/branchview-review` to `skills/review`.
- The `name` field is removed from the frontmatter, so the folder gives the name. In the plugin that is `review`. `branchview skill --install` still writes to `~/.claude/skills/branchview-review`, so that copy is named `branchview-review`.
- Alternative not taken: `name: review` in the frontmatter. It works for the plugin, but an installed copy would then be the personal skill `/review`, which Claude Code lets replace its own `/review` command.
