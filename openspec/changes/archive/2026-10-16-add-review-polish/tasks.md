# Tasks

## 1. Keyboard shortcuts

- [x] 1.1 Add the window key listener with the typing, composition and modifier rules from design.md; verify with Vitest tests that `j` in a textarea and Ctrl+`j` do nothing
- [x] 1.2 `j` / `k` over the tree's visible files, respecting mode and filter; verify with Vitest tests including the first and last file
- [x] 1.3 `n` / `p` over unresolved threads across files (outdated first, then by line, skipping resolved and folded threads), opening the target file and scrolling after render; verify the ordering with Vitest tests
- [x] 1.4 `v` toggles viewed on a changed file and does nothing on an unchanged one; verify with a Vitest test
- [x] 1.5 `c` opens the editor from the line selection or the browser text selection, with the "Select lines first" hint; verify the selection mapping with Vitest tests on rendered diff rows
- [x] 1.6 Ctrl+Enter and Cmd+Enter save, Esc cancels, both handled in the editor; verify with Vitest component tests
- [x] 1.7 `?` help overlay with focus trap, Esc to close, Cmd on macOS; verify with Vitest component tests

## 2. Performance

- [x] 2.1 Virtualise the tree with `@tanstack/react-virtual` over memoised flattened rows; verify with a Vitest test that 2,000 files render fewer than 100 row elements and that building the rows for 20,000 paths takes under 200 ms
- [x] 2.2 Add the 20 entry content cache keyed by path, side and blob id, and prefetch the next file when idle; verify with Vitest tests that `j` to a prefetched file makes no request and that a new blob id misses the cache
- [x] 2.3 Build diffs over 1,500 lines in a Web Worker, render without highlighting first, then with it; verify with a Vitest test that the worker and main thread give the same lines for a fixture
- [x] 2.4 Add a 2,000 file temp repo fixture to the unit tests and verify `GET /api/reviews/{id}` answers in under 500 ms on it; batch any per-file git call that makes it slower
- [x] 2.5 Measure opening the 2,000 file fixture and a 4,000 line diff in a browser against the spec's times and record the numbers in the pull request description

## 3. Agent skill

- [x] 3.1 Write `skills/branchview-review/SKILL.md` with the loop and the rules in design.md, following the repo's skill format; verify by reading it against every scenario of the `agent-skill` spec
- [x] 3.2 Embed the skill in the tool and add `branchview skill`; verify with a unit test that the printed bytes equal the repo file and that nothing else is written to stdout
- [x] 3.3 Set the MCP server instructions to the loop summary; verify with a unit test that the summary names every tool the skill's loop names

## 4. branchview doctor and macOS

- [x] 4.1 Add `branchview doctor` with the checks, line format, summary and exit codes in design.md, using fakes for git and az; verify each scenario of the "Machine check" requirement with unit tests
- [x] 4.2 Compute the review identity from `git rev-parse --show-toplevel`, lower-casing only on Windows; verify with platform-skipped unit tests for a case-different Windows path and a macOS `/tmp` path
- [x] 4.3 Add the macOS fallback folders for finding `git` and `az`; verify with unit tests over a fake file system
- [x] 4.4 Audit for Windows-only APIs (CA1416 on, grep for `Registry`, `System.Management`, `cmd.exe` and hard-coded `\`), fix what is found, and verify the build passes with warnings as errors

## 5. README

- [x] 5.1 Write `README.md` with the sections in design.md; verify every command in it runs as written on Windows
- [x] 5.2 Verify `claude mcp add branchview -- branchview` after a local install lists the BranchView tools in Claude Code
- [x] 5.3 Verify the `dnx` form from the README starts the server on a machine without the tool installed and lists the tools in Claude Code

## 6. Verify

- [x] 6.1 `dotnet test --project test/BranchView.UnitTests`, `npm test` and `npm run build` pass, and `build.ps1` produces a package
- [ ] 6.2 On a Mac: build with the README's commands, install the package, run `branchview doctor`, connect Claude Code, and run one full review loop on a throwaway repo with the browser opening through `open`
- [x] 6.3 On Windows: run one full review loop on a throwaway repo using only keyboard shortcuts on the page
- [x] 6.4 Run `openspec validate add-review-polish --strict` and confirm it passes
