# exoinvestigate-report: design notes

- Sections are stored by key: `summary`, `rootCause`, `impact`, `resolution`. The order of the report is a list of
  finding ids; a finding is in the report when it has `inReport`.
- `Report.Write` builds the Markdown in the investigation skill's Phase 6 shape: header facts, Summary, Root Cause,
  Timeline (the markers the agent or the engineer put on the timeline), Evidence (numbered findings, then "Ruled out"),
  Impact, Resolution, Queries Used (distinct KQL of the evidence behind the findings shown, with the store and
  timespan), and the threads appendix. Line endings are `\n`.
- Redaction (`Redaction.Redact`): emails; and 7 to 19 digits optionally spaced or dashed (phone, ID and card
  numbers) that are not part of a word, a GUID, a date,
  a time or a build number such as `20261023.4`. The footer counts the replacements and says names are not found.
- Finishing writes `report.md` atomically in the investigation's folder, sets the outcome, and sends the agent a
  `finished` notice. Reopening clears the outcome; the file stays.
- Next steps follow ExoRelease's follow-ups: `changesThings` steps need `confirmed` before `mark_next_step_done`; steps
  the engineer adds count as confirmed. Confirming sends a `next-step-confirmed` notice.
