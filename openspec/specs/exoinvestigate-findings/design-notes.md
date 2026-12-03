# exoinvestigate-findings: design notes

- A finding's strength is the strongest of its linked evidence that is done: `confirmed` (a stream read), then
  `serviceComputed` (a state or other service result), then `claim` (KQL); `unbacked` with none.
- The agent's tool `update_finding` accepts the statuses `open` and `inconclusive` only, and is refused when the
  engineer set the status last (`StatusBy`). A changed statement, or evidence the finding did not have, sets a
  `confirmed` or `rejected` finding back to `open`.
- The engineer decides through `PUT /api/findings/<id>` with a status and, optionally, whether it is in the report.
  Confirming puts the finding in the report unless the request says otherwise.
- Notices to the agent: `finding-added` (a finding the engineer wrote), `finding-confirmed`, `finding-rejected`,
  `finding-inconclusive`, `finding-open`.
- A dragged chart range is also sent as the page's selection, item type `chart-range`, item ref
  `<evidence id>@<from>/<to>`, so `get_selection` names it.
