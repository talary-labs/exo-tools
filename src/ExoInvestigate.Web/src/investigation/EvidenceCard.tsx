import { AlertIcon, SyncIcon, useBusy } from "@exo/ui";
import { useEffect, useState, type ReactNode } from "react";
import { api } from "../api/client";
import type { Cell, Evidence, InsightsThread, KqlColumn, TimelineMarker } from "../api/types";
import { Anchored } from "./Anchored";
import { ChartView } from "./ChartView";
import { Chip, EnvChip, formatTime, QueryBlock, StrengthChip } from "./parts";
import { RowsDialog } from "./RowsDialog";

const statusText: Record<Evidence["status"], string> = { running: "Running", done: "Done", failed: "Failed", stopped: "Stopped" };

interface EvidenceCardProps {
  evidence: Evidence;
  contextId: string;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  /** The case's IDs, marked in the query. */
  highlight: readonly string[];
  markers: readonly TimelineMarker[];
  readOnly: boolean;
  onError: (message: string) => void;
  /** The engineer dragged over a range of the chart. */
  onRange: (evidence: Evidence, from: string, to: string) => void;
  onPoint: () => void;
}

/** One piece of proof: what was read, where, from which environment, how much came back and how strong it is. */
export function EvidenceCard({ evidence, contextId, threads, renderThread, highlight, markers, readOnly, onError, onRange, onPoint }: EvidenceCardProps) {
  const [showRows, setShowRows] = useState(false);
  const [rerunning, runRerun] = useBusy();
  const [saving, runSave] = useBusy();
  const [saved, setSaved] = useState(false);
  const rows = useChartRows(evidence);
  const isStream = evidence.kind === "stream";
  const summary = isStream
    ? `${evidence.retrieved ?? evidence.rowCount} events · ${evidence.reachedEnd ? "reached the end" : "did not reach the end"}`
    : evidence.status === "done"
      ? `${evidence.rowCount.toLocaleString()} ${evidence.rowCount === 1 ? "row" : "rows"}${evidence.capped ? ` · capped at ${evidence.rowCap.toLocaleString()}, more exist` : ""}`
      : evidence.status === "running"
        ? "Running…"
        : evidence.error ?? "";

  return (
    <Anchored
      contextId={contextId}
      itemType="evidence"
      itemRef={evidence.id}
      anchor={{ title: evidence.title, subtitle: `${evidence.routeLabel} · ${evidence.environment}`, detail: evidence.query.slice(0, 300) }}
      label={`evidence ${evidence.title}`}
      threads={threads}
      renderThread={renderThread}
      className={`evidence-card status-${evidence.status}`}
      onPoint={onPoint}
    >
      <div className="card-head">
        <h3>{evidence.title}</h3>
        <span className="spacer" />
        <Chip className={`evidence-status status-${evidence.status}`}>{statusText[evidence.status]}</Chip>
        <Chip title={evidence.targetLabel ?? undefined}>{evidence.routeLabel}</Chip>
        <EnvChip environment={evidence.environment} />
        <StrengthChip strength={evidence.strength} label={evidence.strengthLabel} />
      </div>
      <QueryBlock query={evidence.query} highlight={highlight} />
      <div className="card-foot">
        <span className={evidence.status === "failed" || evidence.status === "stopped" ? "error-text" : "hint"}>{summary}</span>
        {evidence.asAt && <span className="hint">· as at {formatTime(evidence.asAt, true)} UTC</span>}
        {evidence.timespan && <span className="hint">· store window {evidence.timespan}</span>}
        {evidence.inlineOverride !== null && <span className="hint">· {evidence.inlineOverride} rows sent to the agent in full</span>}
        {evidence.personalData && <span className="hint">· personal data asked for, audit-logged: {evidence.personalDataReason}</span>}
        <span className="spacer" />
        {evidence.status === "done" && (
          <button title="Show every row the query returned, with a filter" type="button" className="link-button" onClick={() => setShowRows(true)}>
            Open {isStream ? "events" : "rows"}
          </button>
        )}
        {evidence.rerunnable && !readOnly && (
          <button title="Run the same query again now"
            type="button"
            className="link-button"
            disabled={rerunning}
            onClick={() =>
              void runRerun(async () => {
                try {
                  await api.rerun(evidence.id);
                } catch (error) {
                  onError(`Could not run the query again. ${error instanceof Error ? error.message : String(error)}`);
                }
              })
            }
          >
            <SyncIcon /> Run again
          </button>
        )}
        {evidence.kind === "kql" && evidence.status === "done" && !readOnly && (
          <button title="Keep this query in the service's saved queries, to run again next time"
            type="button"
            className="link-button"
            disabled={saving || saved}
            onClick={() =>
              void runSave(async () => {
                try {
                  await api.saveQuery(evidence.id);
                  setSaved(true);
                } catch (error) {
                  onError(`Could not save the query. ${error instanceof Error ? error.message : String(error)}`);
                }
              })
            }
          >
            {saved ? "Saved for the service" : "Save for the service"}
          </button>
        )}
      </div>
      {evidence.warnings.length > 0 && (
        <ul className="evidence-warnings">
          {evidence.warnings.map((warning) => (
            <li key={warning}>
              <AlertIcon /> {warning}
            </li>
          ))}
        </ul>
      )}
      {evidence.chart && evidence.chart !== "table" && rows && (
        <ChartView
          kind={evidence.chart}
          columns={rows.columns}
          rows={rows.rows}
          markers={markers}
          onRange={(from, to) => onRange(evidence, from, to)}
        />
      )}
      {showRows && <RowsDialog evidence={evidence} onClose={() => setShowRows(false)} />}
    </Anchored>
  );
}

/** The rows a chart draws, read once the evidence is done. */
function useChartRows(evidence: Evidence): { columns: KqlColumn[]; rows: Cell[][] } | null {
  const [rows, setRows] = useState<{ columns: KqlColumn[]; rows: Cell[][] } | null>(null);
  useEffect(() => {
    if (!evidence.chart || evidence.chart === "table" || evidence.status !== "done") return;
    let current = true;
    api
      .getRows(evidence.id, 0, 5000)
      .then((page) => current && setRows({ columns: page.columns, rows: page.rows }))
      .catch(() => undefined);
    return () => {
      current = false;
    };
  }, [evidence.id, evidence.chart, evidence.status, evidence.rowCount]);
  return rows;
}
