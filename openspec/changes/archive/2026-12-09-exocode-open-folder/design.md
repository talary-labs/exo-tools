# Design

## Decisions

- A web page cannot start the file manager. The ExoCode server runs on the engineer's computer, so the page posts to `POST /api/reviews/{id}/folder/open` and the server starts the file manager.
- The route takes no body. The server opens `Snapshot.RepoRoot` of the review it finds by id, which is the same path the header shows. The session token that guards every `/api` route guards this one.
- `IFolderOpener` in `Exo.Platform.Processes` starts Explorer by its full path in the Windows folder, with the path quoted by hand, as a bare name also finds a file in the current folder and Explorer splits an unquoted path at a comma. It starts and the launcher that opens addresses on macOS and Linux. It reuses `BrowserLauncher.TryStart`, which keeps the child off the MCP protocol stream. The path is made absolute first, as Explorer shows Documents for a path with forward slashes.
- The exit code of the file manager is not read: Explorer returns 1 when it succeeds.
- Tests register a stand-in opener in `ReviewTestKit`, so no test opens a window.
