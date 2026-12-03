# Design

## Sign-in

`AzCliCredentials` runs `az account get-access-token --resource 499b84ac-1321-427f-aa17-267ca6975798` (the Azure DevOps application) and remembers the token until five minutes before it expires. Newer Azure CLI versions give `expires_on` in Unix seconds; older ones give `expiresOn` in local time, and both are read. When `AZURE_DEVOPS_EXT_PAT` is set, its personal access token is sent as Basic authentication instead, as the `azure-devops` extension did.

A failed token request goes through the same classifier as before, so a missing Azure CLI or a missing login shows the same notices.

## Web API

`AzureDevOpsWebApi` sends GET requests only. Azure DevOps answers a refused token with 401, or with 203 and a sign-in page; either one gets one retry with a fresh token, then the "Run az login" notice. Other failures carry the status code and Azure DevOps' own message. The 30 second timeout stays.

The three addresses are the ones the Azure CLI called before: the pull request list filtered by source branch and active status, the iterations, and the threads with `$iteration` and `$baseIteration`. The JSON is the same, so the parsing stays; the pull request list now comes wrapped in `value`, and the parser takes both shapes.

## Alternatives

- The `Microsoft.TeamFoundationServer.Client` library: the same web calls behind a large package, with nothing gained for three reads.
- `Azure.Identity`'s `AzureCliCredential`: also runs the Azure CLI for the token; a small own class avoids the extra package.

## Measured

On pull request 111456 in Contoso.Cargo.Inspection: 4.9 s through the Azure CLI, 1.5 s through the web API including the sign-in, 0.33 s for each later read.
