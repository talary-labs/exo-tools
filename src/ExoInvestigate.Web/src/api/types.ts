import type { ContextLevel, ExoComment, ExoThread } from "@exo/ui";

export type Environment = "dev" | "stg" | "prd";

export type FindingStatus = "open" | "confirmed" | "rejected" | "inconclusive";

export type ChartKind = "time" | "bar" | "pie" | "table" | "number";

export interface LinkedId {
  name: string;
  value: string;
}

export interface KqlTarget {
  route: string;
  workspace: string | null;
  app: string | null;
  resourceGroup: string | null;
  subscription: string | null;
  cluster: string | null;
  database: string | null;
}

export interface Scope {
  environment: Environment;
  service: string | null;
  streamId: string | null;
  relatedIds: LinkedId[];
  rung: number;
  timeLabel: string;
  from: string | null;
  to: string | null;
  target: KqlTarget | null;
  targetLabel: string | null;
  notes: string[];
  /** Null until the agent states the scope; `waiting` until the engineer confirms it. */
  preflight: "waiting" | "confirmed" | null;
  /** Goes up each time the agent states the scope; a confirm names the version the engineer saw. */
  version: number;
  confirmedAt: string | null;
  confirmedHow: string | null;
}

export interface Evidence {
  id: string;
  kind: "kql" | "stream" | "state" | "mcp";
  title: string;
  route: string;
  routeLabel: string;
  targetLabel: string | null;
  service: string | null;
  tool: string | null;
  environment: Environment;
  query: string;
  timespan: string | null;
  caseId: string | null;
  status: "running" | "done" | "failed" | "stopped";
  error: string | null;
  createdAt: string;
  asAt: string | null;
  rowCount: number;
  capped: boolean;
  rowCap: number;
  inlineOverride: number | null;
  dataFile: string | null;
  chart: ChartKind | null;
  warnings: string[];
  strength: "claim" | "confirmed" | "serviceComputed";
  strengthLabel: string;
  retrieved: number | null;
  reachedEnd: boolean | null;
  eventNumberGaps: number[];
  upToEventNumber: number | null;
  personalData: boolean;
  personalDataReason: string | null;
  rerunOf: string | null;
  rerunnable: boolean;
}

export interface Finding {
  id: string;
  statement: string;
  authorKind: "developer" | "agent";
  status: FindingStatus;
  evidenceIds: string[];
  caseId: string | null;
  explanation: string | null;
  anomaly: string | null;
  readyForReview: boolean;
  inReport: boolean;
  strength: "unbacked" | "claim" | "confirmed" | "serviceComputed";
  strengthLabel: string;
  weak: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface Case {
  id: string;
  title: string;
  ids: LinkedId[];
  note: string | null;
  foundBy: string;
  startedWith: boolean;
}

export interface TimelinePoint {
  at: string;
  label: string;
  detail: string | null;
  evidenceId: string | null;
  eventNumber: number | null;
  error: boolean;
}

export interface TimelineLane {
  name: string;
  kind: "service" | "stream";
  points: TimelinePoint[];
  hidden: number;
}

export interface TimelineMarker {
  id: string;
  at: string;
  label: string;
  kind: "deadLetter" | "deploy" | "note";
  lane: string | null;
}

export interface Timeline {
  from: string | null;
  to: string | null;
  lanes: TimelineLane[];
  markers: TimelineMarker[];
  /** Lanes left out because more cannot be read side by side. */
  moreLanes: number;
}

export interface Report {
  sections: Record<string, string>;
  order: string[];
  outcome: "resolved" | "inconclusive" | null;
  finishedAt: string | null;
  reportFile: string | null;
}

export interface NextStep {
  id: string;
  text: string;
  changesThings: boolean;
  confirmed: boolean;
  proposedBy: string;
  done: boolean;
  doneNote: string | null;
  mayRun: boolean;
}

export interface SavedQuery {
  id: string;
  service: string;
  title: string;
  query: string;
  route: string;
  savedAt: string;
}

export interface Investigation {
  id: string;
  title: string;
  kind: string;
  kindLabel: string;
  startedFrom: string | null;
  folder: string;
  createdAt: string;
  phase: number;
  overview: string | null;
  overviewAt: string | null;
  scope: Scope;
  cases: Case[];
  evidence: Evidence[];
  findings: Finding[];
  timeline: Timeline;
  report: Report;
  nextSteps: NextStep[];
  savedQueries: SavedQuery[];
  warnings: string[];
  level: ContextLevel;
  statusLine: string;
}

export interface InvestigationContext {
  id: string;
  kind: string;
  label: string;
  location: string;
  level: ContextLevel;
  statusLine: string;
  investigationKind: string;
  environment: Environment;
  phase: number;
  cases: number;
  findings: number;
  confirmed: number;
  evidence: number;
  finished: boolean;
}

export interface Session {
  sessionId: string;
  closed: boolean;
  /** True once the developer pressed Finish, while the agent wraps up. */
  finished: boolean;
  agentWaiting: boolean;
  contexts: InvestigationContext[];
}

export interface KqlColumn {
  name: string;
  type: string;
}

export type Cell = string | number | boolean | null | Record<string, unknown> | unknown[];

export interface RowsPage {
  evidenceId: string;
  total: number;
  matched: number;
  offset: number;
  columns: KqlColumn[];
  rows: Cell[][];
}

export interface AnchorSnapshot {
  title: string;
  subtitle: string | null;
  detail: string | null;
}

export interface InsightsThread extends ExoThread {
  contextId: string;
  itemType: "investigation" | "scope" | "case" | "finding" | "evidence" | "chart-range" | "timeline-event" | "report-section" | (string & {});
  itemRef: string;
  anchor: AnchorSnapshot;
  comments: ExoComment[];
}

export interface ReportPreview {
  markdown: string;
  redacted: number;
}

/** An investigation an earlier Claude session holds. */
export interface EarlierInvestigation {
  id: string;
  title: string;
  phase: number;
  finished: boolean;
}

/** An earlier session's investigations; `running` while another process still runs that session. */
export interface EarlierSession {
  sessionId: string;
  lastChanged: string;
  running: boolean;
  investigations: EarlierInvestigation[];
}
