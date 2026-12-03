# Proposal

## Why

The tool started as a review step before merge, so it was called PreMerge. It now also follows an agent's work live and lets the agent point at code, and it works on any branch, including `main`. "PreMerge" names only the first job, and "premerge" is a common CI term that is hard to search for.

## What Changes

- The tool is called BranchView. The command is `branchview`, the package is `BranchView`, and the agent skill is `branchview-review`.
- The `Contoso.Dealership` prefix is dropped from the project, package and folder names.
- Reviews saved under the old name keep their comments, threads and viewed ticks.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `review-comments`: reviews saved by PreMerge are kept.

## Impact

- Every project, namespace, command, environment variable (`BRANCHVIEW_NO_BROWSER`), cookie, header and doc.
- Developers reinstall the tool, register the MCP server as `branchview` and install the new skill.
