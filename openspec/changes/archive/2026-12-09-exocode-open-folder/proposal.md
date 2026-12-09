# Proposal

## Why

The engineer who reads a review in ExoCode often wants the review's folder in the file manager, for example to open a file in another program or to look at files that are not in the diff. The page shows the folder's path but gives no way to open it, so the engineer has to find the folder by hand.

## What Changes

- The review page gets an "Open folder" button beside the repo name. It shows the review's folder in the file manager of the computer ExoCode runs on.
- The page can only ask for the folder of a review that is open. It cannot name a folder.
- When the folder cannot be shown, the page says why.

## Capabilities

### Modified Capabilities

- `exocode-review-page`: the header offers to open the review's folder.

## Impact

- The review page header and the review server.
- A small shared part that starts the file manager, which the other Exo tools can use later.
