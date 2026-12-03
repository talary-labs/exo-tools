# exo-local-server: design notes

Technical facts behind the spec, kept out of it on purpose. Code: `src/Exo.Platform`.

## One process per tool
- `ExoHost.RunMcpAsync` runs the MCP server on stdio; `Console.SetOut(Console.Error)` keeps stdout for the protocol.
  `StandardErrorLogging` sends every log to stderr.
- `LocalWebServer` starts Kestrel on `127.0.0.1` port 0 on first use; `PageUrl(path)` adds `?token=`.

## Only this engineer's browser
- `ServerSession(toolName, shellPaths)`: 32 random bytes, Base64Url. Header `X-Exo-Token`; cookie
  `<tool>_token_<port>`, HttpOnly, SameSite=Strict, set from `?token=` with a redirect that drops it.
- `AccessCheckMiddleware`: `Host` must be `127.0.0.1:<port>` or `localhost:<port>` (DNS rebinding); GET and HEAD of the
  tool's shell paths and `/assets` pass without the token; everything else needs it (constant-time compare).

## Live updates
- `EventHub<TEvent>` fans `PageEvent`s to subscribers by topic; `EventStream.WriteAsync` writes Server-Sent Events with
  a keep-alive comment every 15 seconds and ends on shutdown.
- `@exo/ui` `connectLive` reopens with backoff (1 second doubling to 30 seconds) and asks the server whether it answers
  before saying it is down.

## Saved state
- `JsonFileStore<T>`: versioned JSON; unreadable files moved to `<name>.corrupt-<stamp>.json`; newer versions refused.
- `AtomicFile.Write`: temp file plus move, retried while Windows holds the file.
- `ToolClaim` and `ClaimInfo`: pid, port, token, session id and start time; a pid reused by a later process does not count.

## Azure DevOps
- `AzRunner` only allows `az account get-access-token`; `AzCliCredentials` caches the token until 5 minutes before
  expiry; `AZURE_DEVOPS_EXT_PAT` wins when set. `AzureDevOpsWebApi` sends GET only and retries once with a new token on
  401 or 203.
