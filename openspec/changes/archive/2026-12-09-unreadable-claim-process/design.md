# Design

## Context

`SessionInfo.ProcessRunning` (ExoCode) and `ClaimInfo.ProcessRunning` (platform) were two copies of one check. Both read
`Process.HasExited`, which on Windows throws `Win32Exception` (access denied) for a protected or elevated process. Only
`ArgumentException` and `InvalidOperationException` were caught. The tool wrappers turned `ExoException` into
`McpException`; any other exception reached the MCP library, which answers with the tool's name and no reason.

## Decisions

- **One check, `RunningProcess.Wrote(pid, writtenAt)` in `Exo.Platform.Processes`.** Both records call it, so the
  two copies cannot drift.
- **A process the account may not ask about counts as running only when it has this program's name.** A tool the
  engineer started with higher rights is the one real case where the file's writer cannot be asked, and it has the
  same process name. Any other program only reuses the number. Answering "not running" for every such process could
  let two live processes save one review; answering "running" for every one would block on a leftover file.
- **`ToolFailure` in `Exo.Platform.Hosting` maps an unexpected exception to `McpException`** with its message and
  type name. Cancellation, `McpException` and `ExoException` keep their own paths. The three tool classes already
  route every tool through a wrapper, so the wrappers are the one place to add it.

## Risks

- The message of an unexpected exception goes to the agent as written. The tools run on the engineer's own machine,
  so nothing leaves it that the agent could not read already.
