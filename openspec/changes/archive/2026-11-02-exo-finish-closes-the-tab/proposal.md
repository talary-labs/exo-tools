# Proposal

## Why

ExoCode's Finish closes the page's tab. ExoRelease and ExoInvestigate left theirs open, so the tools did not act the same.

## What Changes

- Finish in ExoRelease and ExoInvestigate closes the page's tab when the browser allows it. When the browser does not
  allow it, the page stays and says the session is finished.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exo-session`: Finish closes the page's tab.

## Impact

- `@exo/ui`'s session finish, used by the ExoRelease and ExoInvestigate pages.
