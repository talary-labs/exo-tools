import type { Environment, MapRow, Stage, StageState } from "../api/types";

/** The map's vertical bands: stages before any environment, then Dev, Staging and Prod. */
export const zones = ["before", "dev", "stg", "prd"] as const;

export type Zone = (typeof zones)[number];

export const zoneLabel: Record<Exclude<Zone, "before">, string> = { dev: "Dev", stg: "Staging", prd: "Prod" };

export const environmentLabel = (environment: Environment) => zoneLabel[environment];

/** Stages that run side by side, shown stacked in one column. */
export interface StageColumn {
  column: number;
  stages: Stage[];
}

export type RowZones = Record<Zone, StageColumn[]>;

/**
 * Puts each stage in its environment's band, so the same environment lines up across pipelines. A stage with no
 * environment stays in the band of the environment before it, such as tests after a deployment.
 */
export function zonesOf(stages: readonly Stage[]): RowZones {
  const result: RowZones = { before: [], dev: [], stg: [], prd: [] };
  let zone: Zone = "before";
  const ordered = [...stages].sort((a, b) => a.column - b.column);
  for (const stage of ordered) {
    if (stage.environment !== null && zones.indexOf(stage.environment) > zones.indexOf(zone)) zone = stage.environment;
    const columns = result[zone];
    const last = columns.at(-1);
    if (last && last.column === stage.column) last.stages.push(stage);
    else columns.push({ column: stage.column, stages: [stage] });
  }
  return result;
}

/** True when the stage ran or runs: joined by a solid line; stages still to run are joined by a dashed one. */
export const hasRun = (state: StageState) => state !== "notStarted" && state !== "notRun";

/** Whether the line into a column is solid: every stage before it and in it has run. */
export function solidInto(previous: StageColumn | undefined, next: StageColumn): boolean {
  return (previous === undefined || previous.stages.every((s) => hasRun(s.state))) && next.stages.some((s) => hasRun(s.state));
}

export const stateLabel: Record<StageState, string> = {
  passed: "Passed",
  failed: "Failed",
  covered: "Failed, covered by a later run",
  running: "Running",
  waiting: "Waiting for approval",
  stuck: "Stuck",
  notStarted: "Not started",
  notRun: "Not run",
};

/** Minutes since `iso`, at least one. */
export function minutesSince(iso: string | null, now = Date.now()): number | null {
  if (iso === null) return null;
  const at = Date.parse(iso);
  return Number.isNaN(at) ? null : Math.max(1, Math.round((now - at) / 60_000));
}

/** "42 min", "3 h 5 min" or "2 days". */
export function duration(minutes: number): string {
  if (minutes < 60) return `${minutes} min`;
  if (minutes < 48 * 60) {
    const hours = Math.floor(minutes / 60);
    const rest = minutes % 60;
    return rest === 0 ? `${hours} h` : `${hours} h ${rest} min`;
  }
  return `${Math.round(minutes / (24 * 60))} days`;
}

/** The pill under a stage that waits, is stuck or was covered. */
export function pillOf(stage: Stage, now = Date.now()): string | null {
  if (stage.state === "covered" && stage.coveredBy) return `Covered by run ${stage.coveredBy.buildNumber}`;
  if (stage.state === "waiting") {
    const waited = minutesSince(stage.waitingSince ?? stage.startedAt, now);
    return waited === null ? "Waiting" : `Waiting · ${duration(waited)}`;
  }
  if (stage.state === "stuck") {
    const ran = minutesSince(stage.startedAt, now);
    return ran === null ? "Stuck" : `Stuck · ${duration(ran)}`;
  }
  return null;
}

/** The thread anchor key of a stage on a watch's map. */
export const stageItemRef = (watchId: string, stage: Stage) => `${watchId}/${stage.key}`;

/** The rows that carry the same environment, for the dashed links between pipelines. */
export const environmentsOf = (rows: readonly MapRow[]) =>
  zones.filter((zone) => zone !== "before" && rows.some((row) => row.stages.some((s) => s.environment === zone))) as Environment[];
