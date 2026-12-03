# Proposal

## Why

Reading the pull request comments took about five seconds, because each of the three reads started the Azure CLI afresh. The developer waited that long on every refresh, and the refresh every five minutes kept three Azure CLI processes busy.

## What Changes

- BranchView still signs in through the developer's Azure CLI login, but asks the Azure CLI only for a sign-in token, about once an hour. It then reads the pull request, its iterations and its threads from the Azure DevOps web API directly.
- A refresh takes well under a second once the token is known.
- The Azure CLI's `azure-devops` extension is no longer needed, and `branchview doctor` no longer checks for it.
- BranchView still only reads from Azure DevOps.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `azure-devops-pr-threads`: the reads go to the web API with a token from the Azure CLI login; the extension is no longer needed.
- `tool-setup`: the machine check no longer checks the `azure-devops` extension.

## Impact

- Server: a credentials class that asks `az account get-access-token` for an Azure DevOps token and remembers it, and a web API class that sends GET requests with it.
- The az command guard allows only the token request.
- `branchview doctor`, the README and CLAUDE.md.
