# Tasks

## 1. Page

- [x] 1.1 Quick start button and dialog with the six steps and the page controls; verify with page tests
- [x] 1.2 Large diff gate with Load diff, kept while the page is open, also in All changes; verify with page tests
- [x] 1.3 Diff lines scroll sideways, with the line highlight in both layouts; verify with page tests and in the browser
- [x] 1.4 Report failed explanation loads and focus an opened explanation once; verify with page tests

## 2. Server

- [x] 2.1 Deleting a step reply's draft removes the reply and shows the note again; verify with unit tests
- [x] 2.2 Refuse base branch names git would read as options, and guard the fetch arguments; verify with unit tests
- [x] 2.3 Release the branch claim when a review fails to open; verify with unit tests

## 3. Instructions

- [x] 3.1 The skill states the 20 explanation limit; verify with skill tests

## 4. Check

- [x] 4.1 Unit tests, web tests and build pass; `openspec validate --all --strict` passes
