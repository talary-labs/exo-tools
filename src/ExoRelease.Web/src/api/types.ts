import type { ContextLevel, ExoComment, ExoThread } from "@exo/ui";

export type StageState = "passed" | "failed" | "covered" | "running" | "waiting" | "stuck" | "notStarted" | "notRun";

export type Environment = "dev" | "stg" | "prd";

export interface CoveredBy {
  runId: number;
  buildNumber: string;
  commit: string;
  url: string;
}

export interface FailureClassification {
  kind: "ourCode" | "flakyTest" | "infrastructure" | "externalCheck" | (string & {});
  note: string;
}

export interface Stage {
  /** Unique across runs: the run id and the stage's identifier. */
  key: string;
  id: string;
  name: string;
  /** Left to right in the pipeline; parallel stages share a column. */
  column: number;
  environment: Environment | null;
  /** True for a stage that deploys to an environment, drawn large. */
  isEnvironment: boolean;
  state: StageState;
  startedAt: string | null;
  finishedAt: string | null;
  waitingSince: string | null;
  usualMinutes: number | null;
  approvers: string[];
  coveredBy: CoveredBy | null;
  classification: FailureClassification | null;
  reopened: boolean;
}

/** A later run of a pipeline that also carries the change. */
export interface LaterRun {
  runId: number;
  buildNumber: string;
  commit: string;
  url: string;
  /** Where the run is, in plain words, such as "Passed". */
  status: string;
}

export interface MapRow {
  runId: number;
  definitionId: number;
  pipelineName: string;
  kind: string;
  buildNumber: string;
  commit: string;
  url: string;
  /** A later run that also carries the change; the map names it on its pipeline's lane instead of drawing it. */
  later: boolean;
  pullRequest: boolean;
  stages: Stage[];
  /** On a pipeline's own lane, its later runs that also carry the change. */
  alsoIn: LaterRun[];
}

export interface EnvironmentChip {
  environment: Environment;
  state: StageState;
}

export interface BannerAction {
  kind: "link" | "log" | "follow-ups";
  label: string;
  url: string | null;
  stageKey: string | null;
}

export interface StatusBanner {
  level: ContextLevel;
  /** The stage state whose icon the banner shows, as the map's key draws it. */
  state: StageState;
  text: string;
  detail: string | null;
  since: string | null;
  environments: EnvironmentChip[];
  action: BannerAction | null;
}

export interface AttentionStrip {
  text: string;
  stageKey: string;
  url: string;
}

export type Outcome = "merged" | "failed" | "released" | "waitingForApproval" | "stuck";

export interface FollowUp {
  id: string;
  outcome: Outcome;
  outcomeLabel: string;
  text: string;
  changesThings: boolean;
  confirmed: boolean;
  mayRun: boolean;
  proposedBy: "agent" | "developer";
  done: boolean;
  doneNote: string | null;
}

export interface Watch {
  id: string;
  repoId: string;
  commit: string;
  title: string;
  pullRequestId: number | null;
  /** active, completed or abandoned; null for a commit with no pull request. */
  pullRequestStatus: string | null;
  /** The pull request in Azure DevOps; null for a commit with no pull request. */
  pullRequestUrl: string | null;
  stopped: boolean;
  released: boolean;
  banner: StatusBanner;
  strips: AttentionStrip[];
  rows: MapRow[];
  followUps: FollowUp[];
}

export interface PipelineRow {
  definitionId: number;
  name: string;
  kind: string;
  url: string;
  watched: boolean;
  /** The newest watch whose change this pipeline carries. */
  watchId: string | null;
  runId: number | null;
  buildNumber: string | null;
  runUrl: string | null;
  commit: string | null;
  branch: string | null;
  queuedAt: string | null;
  stages: Stage[];
  level: ContextLevel;
  statusLine: string;
}

export interface PipelineList {
  repoId: string;
  state: string;
  message: string | null;
  fetchedAt: string | null;
  pipelines: PipelineRow[];
}

export interface WatchSummary {
  id: string;
  commit: string;
  title: string;
  pullRequestId: number | null;
  pullRequestUrl: string | null;
  level: ContextLevel;
  statusLine: string;
  environments: EnvironmentChip[];
}

export interface RepoContext {
  id: string;
  kind: string;
  label: string;
  location: string;
  level: ContextLevel;
  statusLine: string;
  repoUrl: string;
  defaultBranch: string;
  azureDevOpsState: string;
  azureDevOpsMessage: string | null;
  fetchedAt: string | null;
  watches: WatchSummary[];
}

export interface Session {
  sessionId: string;
  closed: boolean;
  /** True once the developer pressed Finish, while the agent wraps up. */
  finished: boolean;
  agentWaiting: boolean;
  contexts: RepoContext[];
}

export interface AnchorSnapshot {
  title: string;
  subtitle: string | null;
  detail: string | null;
}

/** A thread as ExoRelease serves it: on a stage, a pipeline or a watch. */
export interface ReleaseThread extends ExoThread {
  contextId: string;
  itemType: "stage" | "watch" | "pipeline" | (string & {});
  /** For a stage, `<watchId>/<stage key>`; for a watch, its id; for a pipeline, `<repoId>/<definition id>`. */
  itemRef: string;
  anchor: AnchorSnapshot;
  comments: ExoComment[];
}

export interface StageLog {
  stageKey: string;
  stageName: string;
  stepName: string | null;
  lines: string[];
}

/** A watch an earlier Claude session left open. */
export interface EarlierWatch {
  id: string;
  title: string;
  pullRequestId: number | null;
  repoName: string;
  pullRequestUrl: string | null;
}

/** An earlier session's open watches; `running` while another process still runs that session. */
export interface EarlierSession {
  sessionId: string;
  lastChanged: string;
  running: boolean;
  watches: EarlierWatch[];
}
