import { ChevronDownIcon, DatabaseIcon, HistoryIcon, HomeIcon, LightBulbIcon, PersonIcon } from "@exo/ui";
import { useState, type ReactNode } from "react";
import type { Investigation, InsightsThread } from "../api/types";
import { statusLabel } from "./parts";

/** What the content column shows: one of the tree's items. */
export type View =
  | { kind: "overview" }
  | { kind: "case"; id: string }
  | { kind: "timeline" }
  | { kind: "findings"; status: string | null }
  | { kind: "evidence"; route: string | null }
  | { kind: "account" };

export const sameView = (a: View, b: View) => JSON.stringify(a) === JSON.stringify(b);

interface TreeProps {
  investigation: Investigation;
  threads: readonly InsightsThread[];
  view: View;
  onChange: (view: View) => void;
}

/** The investigation's tree on the left: Overview, Cases, Timeline, Findings, Evidence and Account state. */
export function Tree({ investigation, threads, view, onChange }: TreeProps) {
  const [closed, setClosed] = useState<Record<string, boolean>>({});
  const waiting = (itemType: string, itemRef: string | null) =>
    threads.filter((t) => t.itemType === itemType && (itemRef === null || t.itemRef === itemRef) && !t.resolved && t.comments.at(-1)?.author.kind === "agent").length;
  const ready = investigation.findings.filter((f) => f.readyForReview && f.status === "open").length;
  const statuses = ["confirmed", "open", "inconclusive", "rejected"] as const;
  const routes = [...new Set(investigation.evidence.map((e) => e.routeLabel))];

  const item = (target: View, icon: ReactNode, label: string, badge?: ReactNode, count?: number) => (
    <button title={`Show ${label}`} type="button" className={`tree-item${sameView(view, target) ? " selected" : ""}`} aria-current={sameView(view, target) ? "page" : undefined} onClick={() => onChange(target)}>
      {icon}
      <span className="tree-label">{label}</span>
      {badge}
      {count !== undefined && <span className="tree-count">{count}</span>}
    </button>
  );
  const group = (key: string, head: ReactNode, children: ReactNode) => (
    <div className="tree-group">
      <div className="tree-group-head">
        <button title={`${closed[key] ? "Open" : "Close"} ${key}`} type="button" className="tree-toggle" aria-expanded={!closed[key]} aria-label={`${closed[key] ? "Open" : "Close"} ${key}`} onClick={() => setClosed({ ...closed, [key]: !closed[key] })}>
          <ChevronDownIcon />
        </button>
        {head}
      </div>
      {!closed[key] && <div className="tree-children">{children}</div>}
    </div>
  );
  const badge = (count: number, title: string) => (count > 0 ? <span className="tree-badge" title={title}>{count}</span> : null);

  return (
    <nav className="tree card" aria-label="Investigation">
      {item({ kind: "overview" }, <HomeIcon />, "Overview", badge(waiting("investigation", null) + waiting("scope", null), "The agent asked you something"))}
      {group(
        "cases",
        item({ kind: "case", id: investigation.cases[0]?.id ?? "" }, <PersonIcon />, "Cases", null, investigation.cases.length),
        investigation.cases.map((c) => (
          <div key={c.id}>{item({ kind: "case", id: c.id }, null, `${c.title}${c.startedWith ? " · started with" : ""}`, badge(waiting("case", c.id), "The agent asked you something"))}</div>
        )),
      )}
      {item({ kind: "timeline" }, <HistoryIcon />, "Timeline")}
      {group(
        "findings",
        item({ kind: "findings", status: null }, <LightBulbIcon />, "Findings", badge(ready, "Findings wait for your decision"), investigation.findings.length),
        statuses.map((status) => {
          const count = investigation.findings.filter((f) => f.status === status).length;
          return count > 0 ? <div key={status}>{item({ kind: "findings", status }, null, `${statusLabel[status]} · ${count}`)}</div> : null;
        }),
      )}
      {group(
        "evidence",
        item({ kind: "evidence", route: null }, <DatabaseIcon />, "Evidence", null, investigation.evidence.length),
        routes.map((route) => (
          <div key={route}>{item({ kind: "evidence", route }, null, route, null, investigation.evidence.filter((e) => e.routeLabel === route).length)}</div>
        )),
      )}
      {item({ kind: "account" }, <HistoryIcon />, "Account state", null, investigation.evidence.filter((e) => e.kind === "state").length || undefined)}
    </nav>
  );
}
