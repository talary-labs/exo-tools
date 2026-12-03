# Tasks

## 1. Markdown

- [x] 1.1 Preview control on a Markdown file; verify with a page test
- [x] 1.2 Render comments, notes, the pull request description and the preview with GitHub's Markdown rules, no raw HTML; verify with a page test

## 2. Reopen

- [x] 2.1 Reopen route that withdraws the finish and any finish the agent has not received; verify with server tests
- [x] 2.2 `open_review` on a closed review withdraws a finish; verify with a server test
- [x] 2.3 "Reopen review" in the header of a finished review; verify with a page test

## 3. Conversation tab

- [x] 3.1 Rename Agent Notes to Conversation and show it when there are drafts, sent comments, agent replies or notes; verify with tab tests
- [x] 3.2 Sections Drafts (with Send to agent), With the agent, Waiting for you, Done and Notes, each item opening its lines; verify with page tests

## 4. All changes view

- [x] 4.1 "All changes" node at the top of the Changed Files tree, kept in the address; verify with page tests
- [x] 4.2 Every changed file's diff one after the other, each with its header, threads and comment controls, loading as it scrolls into view; verify with page tests

## 5. Instructions

- [x] 5.1 Skill and server instructions: after each batch, one short chat line per comment with what was asked, what was done and whether it was resolved; verify with skill tests

## 6. Unsaved comments

- [x] 6.1 Keep the text of every open comment and reply editor across files, tabs, the All changes view and a reload of the tab, and forget it on save or cancel; verify with page tests
- [x] 6.2 Tree marker for files with unsaved text, and the Comments filter keeps them; verify with page tests

## 7. Themes

- [x] 7.1 Dark in VS Code's Visual Studio Dark colours for the page, the diff and read-only code; verify with the build
- [x] 7.2 A VS Code Light theme between Light and Dark in the theme switch; verify with theme tests
- [x] 7.3 A Theme list with System, GitHub Light and Dark, VS Code Light and Dark, and Azure DevOps Light and Dark; earlier choices still load; verify with theme, settings and header tests

## 8. Check

- [x] 8.1 Run `openspec validate conversation-tab-and-all-changes --strict`
