# exoinvestigate-timeline-and-charts: design notes

- The timeline is built on the server (`Timeline.Build`) from the saved rows of done evidence: lanes are grouped by
  `AppRoleName` or `cloud_RoleName` (else the evidence title); a point's label is the first of `Name`, `name`,
  `eventType`, `ExceptionType`, `type`, `OperationName`, `Message`; errors use the same test as the sample. Evidence
  shown as a chart and queries with `summarize` give no points. At most 300 points per lane (every error first,
  the rest spread) and 12 lanes (stream lanes and the scope's service first, then most errors, then most points).
- Deploy markers: the first row of each new `AppVersion` (or `application_Version`) per role; kept only for roles
  with a lane or the scope's service. A role belongs to the service when its letters and digits contain the service's
  (without `Contoso.`), for example `contoso-fleet-docksettings-subscriber` and
  `Contoso.Fleet.DockSettings`.
- One version that reaches several services within ten minutes is one marker, "<version> deployed (<n> services)".
- The page draws the timeline in SVG; marker labels close together go on up to four rows, and a label with no free
  row is left out (its line stays, with the label on hover).
- Charts use Apache ECharts 5.6 (tree-shaken: bar, line, pie, brush, mark line). A time chart with one text column
  and one number column is split into one series per text value. Up to 60 buckets draw as stacked bars, more as lines.
  A page with no 2D canvas shows a note instead of a chart.
- The account panel picks the state read whose `upToEventNumber` is the chosen event, or the nearest below it.
