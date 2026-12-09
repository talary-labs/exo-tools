# exo-session Specification

## Purpose
One session can work on more than one thing at once: several repos, several cases, several namespaces. Each is a
context. Every tool shows its contexts the same way, in a Session tab that puts what needs the engineer first, and
keeps its work so a new session carries on.

## Requirements

### Requirement: Contexts

A tool SHALL hold any number of contexts in one session. Each context SHALL have a kind (such as repo or case), a name,
the local path or address the agent acts in, a level, and a status line in plain words. Each tool SHALL map its own
states onto four levels, most urgent first: needs you, waiting, in progress, done.

#### Scenario: A second repo

- **GIVEN** ExoRelease is open for repo A
- **WHEN** the agent opens it for repo B in the same session
- **THEN** both repos show as contexts, each with its own pipelines and watches

### Requirement: The Session tab

The Session tab SHALL be the first tab of every tool. It SHALL show one banner across all contexts, coloured by the most
urgent level, and one card per context in one column, those that need the engineer first. Each card SHALL show the
context's name, local path, level and status line, the tool's own summary, and the tool's actions.

#### Scenario: Needs you first

- **GIVEN** repo A is done and repo B has a failed watched change
- **WHEN** the engineer opens the Session tab
- **THEN** repo B's card is first and the banner is red

#### Scenario: Summary in plain words

- **WHEN** the Session tab shows three repos, one failed and two done
- **THEN** the banner says "3 repos in this session" and "1 needs you, 2 done"

#### Scenario: No context yet

- **WHEN** the tool has no context
- **THEN** the Session tab says how to start, such as asking the agent to open the tool for a repo

### Requirement: The context switcher

The header SHALL offer a drop-down of every piece of work in the session, with a status dot in the level's colour of
the one shown. It SHALL look the same in every tool. Each entry SHALL name the kind of work and its name, and SHALL say
"needs you" when that work needs the engineer. Picking an entry SHALL show that work. In ExoRelease an entry is a repo;
in ExoInvestigate it is an investigation; in ExoCode it is a review of one repo and branch, with the worktree folder
named when the branch is checked out in a linked worktree, and with the reviews of one repo listed together under the
repo's name.

#### Scenario: Switch repo

- **WHEN** the engineer picks repo B in the switcher
- **THEN** the page shows repo B's pipelines

#### Scenario: Switch review

- **GIVEN** the session opened ExoCode reviews of `feature/x` in Shop.Api and of `fix/y` in Shop.Web
- **WHEN** the engineer picks `Shop.Web · fix/y` in the drop-down
- **THEN** the page shows the review of `fix/y`

#### Scenario: Two branches of one repo

- **GIVEN** the session reviews `feature/x` in the main folder of Shop.Api and `feature/z` in its linked worktree
  folder `shop-z`
- **WHEN** the engineer opens the drop-down
- **THEN** both reviews are listed under Shop.Api, and the `feature/z` entry names the worktree `shop-z`

#### Scenario: Only one piece of work

- **GIVEN** the session has one review open
- **WHEN** the engineer opens ExoCode
- **THEN** the drop-down shows that one review

### Requirement: Work carries on in a new session

ExoRelease and ExoInvestigate SHALL keep the work of each Claude session apart, on the engineer's machine and outside
any repo: its repos, watches, investigations and threads. A new Claude session SHALL start with no work, and the agent
SHALL hear only about its own session's work. A reload of the tools in the same session SHALL find its work again.
Work that belongs to a branch SHALL stay with the branch, as ExoCode reviews do. Only one process at a time SHALL
change a session's work.

#### Scenario: New session

- **GIVEN** a session watched a change in repo A and ended
- **WHEN** a new session opens ExoRelease
- **THEN** it shows no repo and no watch of its own, and lists the watch under "From earlier sessions"

#### Scenario: Reload in the same session

- **GIVEN** the session watches a change
- **WHEN** the tools restart in the same session
- **THEN** the watch, its follow-ups and its threads are there

#### Scenario: Two sessions at once

- **GIVEN** session 1 watches pull request 101 in repo A
- **WHEN** session 2 watches pull request 202 in repo A
- **THEN** each session's agent is told only about its own pull request

#### Scenario: Another session holds the work

- **GIVEN** another running process of the same Claude session has the tool open
- **WHEN** the agent opens the tool
- **THEN** the tool refuses and says another process holds it
- **AND** the agent asks the engineer before opening it again with take over

#### Scenario: Taken over

- **GIVEN** this session's tool was taken over by another process of the same session
- **WHEN** the tool notices
- **THEN** this session's page says it is closed and changes nothing more

### Requirement: Bring in work from an earlier session

The page SHALL list the watches and investigations that earlier sessions left, newest first, and the engineer SHALL be
able to bring one into this session. When the agent watches a change, or opens an investigation by its id, that an
earlier session left, the tool SHALL bring it in. Brought-in work SHALL keep its follow-ups and threads, and SHALL
leave the earlier session. Work that a running session holds SHALL stay there. Work of a session that has not changed
for 30 days SHALL be deleted.

#### Scenario: The agent watches the same change again

- **GIVEN** yesterday's session watched pull request 114066 with a follow-up "Close bug 256540"
- **WHEN** today's agent watches pull request 114066
- **THEN** the watch moves to today's session with that follow-up, and yesterday's session no longer has it

#### Scenario: The engineer brings one in

- **GIVEN** the Change tab lists a watch under "From earlier sessions"
- **WHEN** the engineer clicks Bring here
- **THEN** the watch opens in this session, with its repo

#### Scenario: The earlier session still runs

- **GIVEN** a running session watches pull request 101
- **WHEN** another session's agent watches pull request 101
- **THEN** that session gets a watch of its own, and the Bring here button for the running session's watch is off

### Requirement: Finish ends the session's work

When the engineer confirms Finish, ExoRelease SHALL stop every watch of the session and read nothing more from Azure
DevOps, and ExoInvestigate SHALL keep its unfinished investigations saved for a later session. Drafts SHALL be sent
with the finish. The agent's wait SHALL return that the engineer finished, once; the watcher command SHALL end on it.
The page SHALL close its tab when the browser allows it, as ExoCode's Finish does. Until the agent closes the session, the page SHALL say the session is finished and Claude is wrapping up.

#### Scenario: Finish in ExoRelease

- **GIVEN** the session watches 3 changes
- **WHEN** the engineer presses Finish and confirms "Stop watching 3 changes and finish?"
- **THEN** every watch stops, the agent is told the engineer finished, and the header says "Finished. Claude is wrapping up."

#### Scenario: The tab closes

- **GIVEN** ExoRelease opened its page in a tab of its own
- **WHEN** the engineer finishes
- **THEN** the tab closes; in a tab the browser does not let the page close, the page stays and says it is finished

#### Scenario: Drafts go with it

- **GIVEN** the engineer has 2 drafts
- **WHEN** the engineer finishes
- **THEN** the agent gets the 2 comments marked as finished, and is not told a second time

#### Scenario: Finish in ExoInvestigate

- **GIVEN** an investigation is not finished
- **WHEN** the engineer finishes the session
- **THEN** the investigation stays saved, and a later session lists it under "From earlier sessions"

### Requirement: A leftover claim of another program

A tool SHALL treat the process that held its work as ended when the process its claim names is now another program, including a program the system does not let the tool ask about.

#### Scenario: The process number went to a protected program

- **GIVEN** the process that held the tool ended without giving it up
- **AND** the computer gave its process number to a system program the engineer's account may not ask about
- **WHEN** the agent opens the tool
- **THEN** the tool opens without asking to take over

### Requirement: A failed call says why

A tool call that fails SHALL tell the agent the reason, also when the tool did not expect the failure.

#### Scenario: Unexpected failure

- **WHEN** a tool call fails for a reason the tool did not expect
- **THEN** the error the agent gets says what went wrong
