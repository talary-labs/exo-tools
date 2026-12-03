# Proposal

## Why

When the agent closed an ExoRelease session, an edit box that was already open kept its Save button. Refresh and
"Not covered, reopen" stayed too. A click did nothing, so the page looked broken.

## What Changes

- A closed session's page offers no control that changes things. Open edit boxes close and show the text as it was.
- Controls that only show things, such as tabs, logs, the map key and links to Azure DevOps, stay.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exo-conversation`: a closed session's page offers no control that changes things.

## Impact

- The ExoRelease page only.
