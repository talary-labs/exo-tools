# Proposal

## Why

The review page follows the operating system's light or dark setting, and the developer cannot override it. A developer who keeps Windows light but prefers dark code (or the reverse) has no choice.

The page also forgets the diff layout choice each time BranchView starts again, although the spec says the choice is remembered for the next visit.

With two Claude Code sessions open, each runs its own BranchView server. Opening the second session's review signs the browser out of the first, and the first page stops loading data.

Helm charts are common in our repos. Their templates mix YAML with template expressions, and today the template expressions get no colours of their own. Helper files (`.tpl`) get no colours at all.

## What Changes

- The page has a theme switch with three choices: System, Light and Dark. System follows the operating system, as today.
- The theme choice and the diff layout choice are remembered in that browser across restarts of BranchView.
- Review pages from several sessions work side by side in one browser.
- Helm template files show the YAML with its usual colours and the template expressions in their own colours, in the diff and in read-only code.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `review-page`: a theme switch, remembered page settings, and colours for Helm templates.
- `local-review-server`: review pages from several servers in one browser.

## Impact

- Page: theme switch, settings cookie, Helm grammars.
- Server: the name of the token cookie. No MCP or skill change.
