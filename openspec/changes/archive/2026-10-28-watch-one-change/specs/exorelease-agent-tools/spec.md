## MODIFIED Requirements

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
