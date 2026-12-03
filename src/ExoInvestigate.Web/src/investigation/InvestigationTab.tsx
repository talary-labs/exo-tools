import { plural, RichText, useBusy } from "@exo/ui";
import { useEffect, useState, type ReactNode } from "react";
import { api } from "../api/client";
import type { Evidence, InsightsThread, Investigation, Timeline, TimelinePoint } from "../api/types";
import { AccountState } from "./AccountState";
import { Anchored } from "./Anchored";
import { EvidenceCard } from "./EvidenceCard";
import { FindingCard } from "./FindingCard";
import { Chip, EnvChip, formatTime, IdChip, sameService } from "./parts";
import { ScopeCard } from "./ScopeCard";
import { TimelineView } from "./TimelineView";
import { Tree, type View } from "./Tree";

const phases = ["Gather", "Pre-flight", "Query", "Timeline", "Anomalies", "Report", "Next steps"];

interface InvestigationTabProps {
  investigation: Investigation;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  readOnly: boolean;
  onError: (message: string) => void;
}

interface Range {
  evidence: Evidence;
  from: string;
  to: string;
}

/** The Investigation tab: the header, the phase bar, the tree on the left and one content column. */
export function InvestigationTab({ investigation, threads, renderThread, readOnly, onError }: InvestigationTabProps) {
  const [view, setView] = useState<View>({ kind: "overview" });
  const [range, setRange] = useState<Range | null>(null);
  const [eventNumber, setEventNumber] = useState<number | null>(null);
  useEffect(() => {
    setView({ kind: "overview" });
    setRange(null);
    setEventNumber(null);
  }, [investigation.id]);

  const point = (itemType: string, itemRef: string, title: string, subtitle: string | null) => () =>
    void api.select({ contextId: investigation.id, itemType, itemRef, anchor: { title, subtitle, detail: null } }).catch(() => undefined);

  const caseIds = investigation.cases.flatMap((c) => c.ids.map((id) => id.value));
  const highlight = [...caseIds, ...(investigation.scope.streamId ? [investigation.scope.streamId] : [])];
  // A chart shows the deploys of the service under investigation only; others would bury them.
  const deploys = investigation.timeline.markers.filter((m) => m.kind === "deploy" && m.lane !== null && sameService(m.lane, investigation.scope.service));
  const evidenceCard = (evidence: Evidence) => (
    <EvidenceCard
      key={evidence.id}
      evidence={evidence}
      contextId={investigation.id}
      threads={threads}
      renderThread={renderThread}
      highlight={highlight}
      markers={deploys}
      readOnly={readOnly}
      onError={onError}
      onRange={(e, from, to) => {
        setRange({ evidence: e, from, to });
        void api
          .select({
            contextId: investigation.id,
            itemType: "chart-range",
            itemRef: `${e.id}@${from}/${to}`,
            anchor: { title: `${e.title}, ${formatTime(from)} to ${formatTime(to)} UTC`, subtitle: "Range on a chart", detail: null },
          })
          .catch(() => undefined);
      }}
      onPoint={point("evidence", evidence.id, evidence.title, evidence.routeLabel)}
    />
  );
  const findingCard = (finding: Investigation["findings"][number]) => (
    <FindingCard
      key={finding.id}
      finding={finding}
      contextId={investigation.id}
      evidence={investigation.evidence}
      cases={investigation.cases}
      threads={threads}
      renderThread={renderThread}
      readOnly={readOnly}
      onError={onError}
      onOpenEvidence={() => setView({ kind: "evidence", route: null })}
      onPoint={point("finding", finding.id, finding.statement, finding.status)}
    />
  );

  return (
    <div className="investigation">
      <Header investigation={investigation} />
      <PhaseBar phase={investigation.phase} />
      {investigation.warnings.map((warning) => (
        <div key={warning} className="warning">
          {warning}
        </div>
      ))}
      <div className="investigation-body">
        <Tree investigation={investigation} threads={threads} view={view} onChange={setView} />
        <div className="investigation-content">
          {range && (
            <RangeBar
              range={range}
              investigation={investigation}
              threads={threads}
              renderThread={renderThread}
              readOnly={readOnly}
              onError={onError}
              onClose={() => setRange(null)}
            />
          )}
          {view.kind === "overview" && (
            <>
              <ScopeCard investigation={investigation} threads={threads} renderThread={renderThread} readOnly={readOnly} onError={onError} />
              <WhereWeAre investigation={investigation} threads={threads} renderThread={renderThread} />
              {investigation.evidence.filter((e) => e.chart === "time" || e.chart === "bar").slice(-1).map(evidenceCard)}
              <section className="card" aria-label="Findings">
                <h2>Findings · {investigation.findings.length}</h2>
                {investigation.findings.length === 0 && <p className="hint">No findings yet. A finding is one statement with its proof; the agent adds them as it digs.</p>}
                <div className="stack">{investigation.findings.map(findingCard)}</div>
              </section>
              {investigation.savedQueries.length > 0 && (
                <section className="card" aria-label="Queries saved for the service">
                  <h2>Queries saved for {investigation.scope.service}</h2>
                  <ul className="saved-queries">
                    {investigation.savedQueries.map((q) => (
                      <li key={q.id}>
                        <strong>{q.title}</strong>
                        <pre className="query-block">{q.query}</pre>
                      </li>
                    ))}
                  </ul>
                </section>
              )}
            </>
          )}
          {view.kind === "case" && (
            <CaseView
              investigation={investigation}
              caseId={view.id}
              threads={threads}
              renderThread={renderThread}
              evidenceCard={evidenceCard}
              findingCard={findingCard}
              highlight={highlight}
            />
          )}
          {view.kind === "timeline" && (
            <div className="with-side">
              <TimelineView
                timeline={investigation.timeline}
                title="Timeline"
                selectedEvent={eventNumber}
                onStreamEvent={setEventNumber}
                onPoint={(lane, p: TimelinePoint) => point("timeline-event", `${lane}@${p.at}`, `${lane}: ${p.label}`, formatTime(p.at, true))()}
              />
              <AccountState
                contextId={investigation.id}
                states={investigation.evidence.filter((e) => e.kind === "state")}
                eventNumber={eventNumber}
                streamLabel={investigation.timeline.lanes.find((l) => l.kind === "stream")?.name ?? "the stream"}
              />
            </div>
          )}
          {view.kind === "findings" && (
            <section className="card" aria-label="Findings">
              <h2>{view.status ? `Findings: ${view.status}` : "Findings"}</h2>
              <div className="stack">{investigation.findings.filter((f) => view.status === null || f.status === view.status).map(findingCard)}</div>
            </section>
          )}
          {view.kind === "evidence" && (
            <section aria-label="Evidence" className="stack">
              {investigation.evidence.length === 0 && <div className="pane-message">No evidence yet. Every query the agent runs, and every service result it reads, shows here.</div>}
              {investigation.evidence.filter((e) => view.route === null || e.routeLabel === view.route).toReversed().map(evidenceCard)}
            </section>
          )}
          {view.kind === "account" && (
            <div className="with-side">
              <section className="stack" aria-label="State reads">
                {investigation.evidence.filter((e) => e.kind === "state").map(evidenceCard)}
                {investigation.evidence.every((e) => e.kind !== "state") && <div className="pane-message">No state read yet.</div>}
              </section>
              <AccountState contextId={investigation.id} states={investigation.evidence.filter((e) => e.kind === "state")} eventNumber={null} streamLabel="the stream" />
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

function Header({ investigation }: { investigation: Investigation }) {
  const scope = investigation.scope;
  return (
    <section className="card investigation-header">
      <div className="eyebrow">Investigation · {investigation.kindLabel}</div>
      <div className="investigation-title-row">
        <h1>{investigation.title}</h1>
        <span className="spacer" />
        {scope.streamId && (
          <Chip>
            ID <code>{scope.streamId}</code>
          </Chip>
        )}
        {scope.service && (
          <Chip>
            Service <code>{scope.service}</code>
          </Chip>
        )}
        <EnvChip environment={scope.environment} />
        <Chip>
          {scope.timeLabel}
          {scope.rung < 3 && ` · rung ${scope.rung} of 3`}
        </Chip>
        <Chip className={scope.preflight === "confirmed" ? "preflight-confirmed" : scope.preflight === "waiting" ? "preflight-waiting" : ""}>
          {scope.preflight === "confirmed" ? `Pre-flight confirmed ${formatTime(scope.confirmedAt)}` : scope.preflight === "waiting" ? "Pre-flight waits for you" : "No scope yet"}
        </Chip>
      </div>
      <p className="hint">
        {investigation.startedFrom ? `Started from ${investigation.startedFrom} · ` : ""}saved in <code>{investigation.folder}</code>
      </p>
    </section>
  );
}

function PhaseBar({ phase }: { phase: number }) {
  return (
    <ol className="phase-bar" aria-label="Phases of the investigation">
      {phases.map((name, i) => {
        const n = i + 1;
        const state = n < phase ? "done" : n === phase ? "current" : "next";
        return (
          <li key={name} className={`phase phase-${state}`} aria-current={state === "current" ? "step" : undefined}>
            {state === "done" ? "✓ " : ""}
            {n} {name}
          </li>
        );
      })}
    </ol>
  );
}

function WhereWeAre({ investigation, threads, renderThread }: { investigation: Investigation; threads: readonly InsightsThread[]; renderThread: (t: InsightsThread) => ReactNode }) {
  const confirmed = investigation.findings.filter((f) => f.status === "confirmed").length;
  const waitingForYou = investigation.findings.filter((f) => f.readyForReview && f.status === "open").length;
  return (
    <Anchored
      contextId={investigation.id}
      itemType="investigation"
      itemRef={investigation.id}
      anchor={{ title: investigation.title, subtitle: "Where we are", detail: investigation.overview }}
      label="the investigation"
      threads={threads}
      renderThread={renderThread}
      className="card where-we-are"
    >
      <div className="card-head">
        <h2>Where we are</h2>
        <span className="spacer" />
        {investigation.overviewAt && <span className="chip">Updated by the agent · {formatTime(investigation.overviewAt)}</span>}
      </div>
      {investigation.overview ? <RichText text={investigation.overview} /> : <p className="hint">The agent writes a short account here as the investigation moves.</p>}
      <div className="stat-chips">
        <Chip>{plural(investigation.cases.length, "case", "cases")}</Chip>
        <Chip>
          {plural(investigation.findings.length, "finding", "findings")} · {confirmed} confirmed
          {waitingForYou > 0 ? ` · ${waitingForYou} wait for you` : ""}
        </Chip>
        <Chip>{investigation.evidence.length} evidence</Chip>
      </div>
    </Anchored>
  );
}

interface CaseViewProps {
  investigation: Investigation;
  caseId: string;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  evidenceCard: (evidence: Evidence) => ReactNode;
  findingCard: (finding: Investigation["findings"][number]) => ReactNode;
  highlight: readonly string[];
}

function CaseView({ investigation, caseId, threads, renderThread, evidenceCard, findingCard }: CaseViewProps) {
  const found = investigation.cases.find((c) => c.id === caseId);
  const [timeline, setTimeline] = useState<Timeline | null>(null);
  const [eventNumber, setEventNumber] = useState<number | null>(null);
  // Every reload brings a new investigation, so a query that finished or a new marker shows here too.
  useEffect(() => {
    let current = true;
    if (found) {
      api
        .getTimeline(investigation.id, found.id)
        .then((t) => current && setTimeline(t))
        .catch(() => undefined);
    }
    return () => {
      current = false;
    };
  }, [investigation, found?.id]);

  if (!found) return <div className="pane-message">No case yet. Give the agent one ID in a thread; it finds the rest and adds the case.</div>;
  const evidence = investigation.evidence.filter((e) => e.caseId === found.id);
  const findings = investigation.findings.filter((f) => f.caseId === found.id);
  return (
    <div className="with-side">
      <div className="stack">
        <Anchored
          contextId={investigation.id}
          itemType="case"
          itemRef={found.id}
          anchor={{ title: found.title, subtitle: found.ids.map((i) => `${i.name} ${i.value}`).join(" · "), detail: found.note }}
          label={`case ${found.title}`}
          threads={threads}
          renderThread={renderThread}
          className="card case-card"
        >
          <div className="card-head">
            <h2>{found.title}</h2>
            <span className="spacer" />
            <span className="chip">
              Found by {found.foundBy === "agent" ? "the agent" : "you"}
              {found.note ? ` · ${found.note}` : ""}
            </span>
          </div>
          <div className="id-chips">
            {found.ids.map((id) => (
              <IdChip key={`${id.name}:${id.value}`} id={id} />
            ))}
          </div>
          <p className="hint">Queries on this case filter on these IDs, marked in each query. Findings made here also show in the Findings list.</p>
        </Anchored>
        {timeline && <TimelineView timeline={timeline} title={`${found.title} timeline`} selectedEvent={eventNumber} onStreamEvent={setEventNumber} />}
        <section className="stack" aria-label={`Queries for ${found.title}`}>
          <h2 className="section-title">Queries for this case</h2>
          {evidence.length === 0 && <p className="hint">No query is filed under this case yet.</p>}
          {evidence.map(evidenceCard)}
        </section>
      </div>
      <aside className="stack side">
        <AccountState
          contextId={investigation.id}
          states={evidence.filter((e) => e.kind === "state")}
          eventNumber={eventNumber}
          streamLabel={timeline?.lanes.find((l) => l.kind === "stream")?.name ?? found.title}
        />
        <section className="card side-card" aria-label="Findings for this case">
          <h3 className="side-title">Findings for this case</h3>
          {findings.length === 0 ? <p className="hint">None yet.</p> : <div className="stack">{findings.map(findingCard)}</div>}
        </section>
      </aside>
    </div>
  );
}

interface RangeBarProps {
  range: Range;
  investigation: Investigation;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  readOnly: boolean;
  onError: (message: string) => void;
  onClose: () => void;
}

/** What the engineer can do with a range dragged on a chart: talk about it, or make it a finding for the agent to prove. */
function RangeBar({ range, investigation, threads, renderThread, readOnly, onError, onClose }: RangeBarProps) {
  const [statement, setStatement] = useState("");
  const [adding, runAdd] = useBusy();
  const label = `${range.evidence.title}, ${formatTime(range.from)} to ${formatTime(range.to)} UTC`;
  return (
    <Anchored
      contextId={investigation.id}
      itemType="chart-range"
      itemRef={`${range.evidence.id}@${range.from}/${range.to}`}
      anchor={{ title: label, subtitle: "Range on a chart", detail: null }}
      label={`the range ${label}`}
      threads={threads}
      renderThread={renderThread}
      className="card range-bar"
    >
      <div className="card-head">
        <strong>Selected {label}</strong>
        <span className="hint">The agent sees it as what you point at.</span>
        <span className="spacer" />
        <button title="Stop pointing at this; the agent no longer sees it as selected" type="button" className="link-button" onClick={onClose}>
          Clear
        </button>
      </div>
      {!readOnly && (
        <form
          className="range-finding"
          onSubmit={(event) => {
            event.preventDefault();
            if (!statement.trim()) return;
            void runAdd(async () => {
              try {
                await api.addFinding(investigation.id, statement.trim(), [range.evidence.id], range.evidence.caseId);
                setStatement("");
                onClose();
              } catch (error) {
                onError(`Could not add the finding. ${error instanceof Error ? error.message : String(error)}`);
              }
            });
          }}
        >
          <input aria-label="Your finding" placeholder="Write a finding about this range, such as 'Failures start at the deploy'" value={statement} onChange={(e) => setStatement(e.target.value)} />
          <button title="Add your finding about this range" type="submit" className="secondary" disabled={adding || !statement.trim()}>
            Add finding
          </button>
        </form>
      )}
    </Anchored>
  );
}
