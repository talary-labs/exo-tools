# Proposal

## Why

ExoRelease named a watched pull request as "PR 123" but gave no way to open it. The engineer had to find it in Azure
DevOps by hand.

## What Changes

- Where ExoRelease names a watched pull request, the name links to the pull request in Azure DevOps and opens in a new
  tab: the status banner, the Session tab and the watches from earlier sessions.
- The watch list beside the map stays one button that shows the change; the banner of the selected change holds the
  link.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `exorelease-watch`: a watched pull request links to Azure DevOps.

## Impact

- ExoRelease's watch views give the pull request's address; its page shows the links.
