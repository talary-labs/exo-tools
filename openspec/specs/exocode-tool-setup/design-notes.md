# exocode-tool-setup design notes

Implementation facts moved out of spec.md. Code is the source of truth; these are notes, not requirements.

## Requirement: Install from the team plugin

- The marketplace is named `exo`; it was the team plugin marketplace when the tool was BranchView.
- The plugin starts the tool with `dotnet dnx` from the team's NuGet feed, pinned to the plugin's version.
