# Tasks

## 1. Server

- [x] 1.1 Credentials from `az account get-access-token`, remembered until shortly before expiry, with the personal access token override; verify with credentials tests
- [x] 1.2 GET-only web API client with one retry on a refused token and Azure DevOps' error message; verify with web API tests
- [x] 1.3 The pull request, iterations and threads read from the web API; verify with reader tests of the three addresses
- [x] 1.4 The az command guard allows only the token request; verify with guard tests

## 2. Tooling

- [x] 2.1 `branchview doctor` drops the extension check; verify with doctor tests
- [x] 2.2 README and CLAUDE.md say the Azure CLI is used for the login and the web API for the reads

## 3. Check

- [x] 3.1 Time a real read-only pull request read through the Azure CLI and through the web API
- [x] 3.2 Install and refresh a real review's pull request comments
