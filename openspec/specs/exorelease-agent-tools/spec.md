# exorelease-agent-tools Specification

## Purpose
The tools the agent uses to run ExoRelease from the chat, beside the loop tools every Exo tool shares, and the skill
that tells it how.

## Requirements

### Requirement: The release tools

The ExoRelease server SHALL offer the agent, beside `wait_for_feedback`, `reply_in_thread`, `set_item_status`,
`get_selection` and `close_session`:

| Tool | What it does |
| --- | --- |
| `open_release` | Opens a repo's watch page; returns the page address, the repo's id and context header, how many pipelines it has and the watches |
| `list_pipelines` | Reads the repo's pipelines again; returns each with its kind, level and status line |
| `watch_change` | Watches a pull request, active or completed, or else a commit or the checked-out commit; returns the banner, each lane's stages with the later runs named, and the follow-ups |
| `get_watch_status` | Reads again and returns where a watch is now |
| `propose_follow_ups` | Adds follow-ups for outcomes, each marked as changing things or not |
| `mark_follow_up_done` | Marks a follow-up done, refused before the engineer confirmed one that changes things |
| `classify_failure` | Records a failed stage's class: our code, flaky test, infrastructure or external check |
| `get_stage_log` | Returns the end of a stage's failed step log |
| `stop_watch` | Stops a watch |

#### Scenario: Open and watch

- **WHEN** the agent opens ExoRelease for a repo and watches active pull request 112852
- **THEN** it gets the page address and the watch's banner, such as "Running the PR checks"

#### Scenario: Page already open

- **GIVEN** the page is open in the browser
- **WHEN** the agent opens ExoRelease again
- **THEN** no second browser tab opens and the agent is told the page is open

#### Scenario: Pipelines on request

- **WHEN** the agent opens ExoRelease
- **THEN** it gets how many pipelines the repo has, not each one, and calls `list_pipelines` when the developer asks
  about the repo's pipelines

### Requirement: Errors are plain

When a tool cannot do what it was asked, it SHALL say why in one plain sentence the agent can pass on, and change nothing.

#### Scenario: Unknown watch

- **WHEN** the agent asks for the status of a watch that does not exist
- **THEN** it is told there is no such watch

### Requirement: A watcher command for the background

ExoRelease SHALL offer `exorelease watch`, which waits until something waits for the agent, prints one line and ends,
without taking it. It SHALL say "ExoRelease is not running." and end when no ExoRelease runs.

#### Scenario: Something waits

- **GIVEN** the agent runs `exorelease watch` in the background
- **WHEN** a watched stage fails
- **THEN** the command prints "ExoRelease: 1 item waits for you. Call wait_for_feedback." and ends

### Requirement: Open by hand

`exorelease open` SHALL open the page for the repo of the current folder, or the folder given with `--repo`, print the
address, open the browser unless `--no-browser` is given, and serve until stopped.

#### Scenario: Open by hand

- **WHEN** the engineer runs `exorelease open --no-browser` in a repo
- **THEN** the page address is printed and the page serves until Ctrl+C

### Requirement: The skill

The `exorelease` plugin SHALL carry a skill that tells the agent the loop: open, watch, propose follow-ups, wait in the
background, classify failures before any fix, never approve, ask before anything that changes things, report each item
in one line, and stop the watch when done. It SHALL tell the agent to close a work item with the state the team uses
for done (usually Closed, not Resolved), to read the work item type's states and ask when unsure, and to read a watch's
status before it tells the engineer where a change is. The server SHALL give the agent the same loop in short when it
connects.

#### Scenario: The agent connects

- **WHEN** the agent connects to the ExoRelease server
- **THEN** it reads the loop and the rules before its first call

#### Scenario: Closing a bug

- **GIVEN** a confirmed follow-up says to close bug 1234
- **WHEN** the agent does it
- **THEN** it sets the bug to the team's done state, such as Closed, not to Resolved
