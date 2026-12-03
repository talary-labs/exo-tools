# Proposal

## Why

The job is to keep the Exo tools current without slowing the engineer's machine. Each Claude session starts every Exo
tool through `dotnet dnx`, which keeps a .NET SDK process of about 66 MB waiting beside each tool: about 200 MB per
session for nothing. Every build also carried the same version, 0.1.0, so nothing could tell that a new build was
there, and taking one meant deleting caches by hand.

## What Changes

- Every build gets its own version from the commits that changed Exo: `0.1.<count>`. Commits that only touch docs or
  specs do not count, and once Exo moves into a larger repo, commits outside Exo do not count either.
- The tools are installed once as .NET tools and the plugin starts them directly, one process each.
- A tool checks for a newer version once it is used (its page opens), never in a session that does not use it. The
  page header then says "Update available" with the version.
- One script updates all three tools; it says which tools are still running and can stop them, and reminds the
  engineer to reload the plugin in each Claude session.

## Capabilities

### New Capabilities

- `exo-install-and-update`: how the Exo tools are versioned, installed, started, checked for updates and updated.

### Modified Capabilities

None.

## Impact

- Build: Nerdbank.GitVersioning and `version.json`; the tool projects drop their fixed version.
- `plugins/exo/.mcp.json` starts `exocode`, `exorelease` and `exoinvestigate`; the open skill holds the update script.
- `Exo.Platform`: the version check and its page route; `@exo/ui`: the header's update notice.
- README and the plugin's setup steps.
