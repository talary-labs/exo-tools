# exoinvestigate-agent-tools: design notes

- MCP server `exoinvestigate` (stdio), tools `CoreTools` plus `InsightsTools`: `open_investigation`, `set_scope`,
  `confirm_scope`, `widen_time_range`, `run_query`, `get_rows`, `add_evidence`, `add_case`, `update_case`,
  `add_finding`, `update_finding`, `set_overview`, `set_phase`, `add_timeline_event`, `set_chart`,
  `set_report_section`, `save_query`, `propose_next_steps`, `mark_next_step_done`, `get_investigation`.
- Optional parameters have defaults (`= null`), so the tool schema does not list them as required. The same fix was
  made to `CoreTools` and `ReleaseTools`, and an ExoRelease test checks a tool's required list.
- Instructions: `AgentSkill.LoopSummary`. The full skill is `plugins/exo/skills/investigate/SKILL.md`, embedded in the
  package as `exoinvestigate-investigate.SKILL.md`.
- Notice kinds: `scope-confirmed`, `finding-added`, `finding-<status>`, `query-rerun`, `finished`,
  `next-step-confirmed`.
- `exoinvestigate watch` is the platform's `WatchCommand`, the same as `exorelease watch`.
- The investigation skill lives outside this repo; its "When ExoInvestigate Is Running" section and "Route 3: ADX" are
  not yet added to it.
