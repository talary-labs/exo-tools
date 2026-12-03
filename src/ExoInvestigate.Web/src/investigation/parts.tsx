import { CopyIcon } from "@exo/ui";
import { useState, type ReactNode } from "react";
import type { Environment, Evidence, Finding, FindingStatus, LinkedId } from "../api/types";

export const statusLabel: Record<FindingStatus, string> = {
  open: "Open",
  confirmed: "Confirmed",
  rejected: "Rejected",
  inconclusive: "Inconclusive",
};

export const environmentName: Record<Environment, string> = { dev: "dev", stg: "stg", prd: "prd" };

export function StatusChip({ status }: { status: FindingStatus }) {
  return <span className={`chip status-${status}`}>{statusLabel[status]}</span>;
}

/** How strong a finding's or an evidence's proof is: log only, in the stream, from the service, or unbacked. */
export function StrengthChip({ strength, label, title }: { strength: Finding["strength"] | Evidence["strength"]; label: string; title?: string | null }) {
  return (
    <span className={`chip strength-${strength}`} title={title ?? undefined}>
      {label}
    </span>
  );
}

/** The environment a piece of evidence came from, on every card; production is the dark one. */
export function EnvChip({ environment }: { environment: Environment }) {
  return <span className={`chip env-${environment}`}>{environmentName[environment]}</span>;
}

export function Chip({ children, className = "", title }: { children: ReactNode; className?: string; title?: string }) {
  return (
    <span className={`chip ${className}`} title={title}>
      {children}
    </span>
  );
}

/** One ID of a case, with a button that copies its value. */
export function IdChip({ id }: { id: LinkedId }) {
  const [copied, setCopied] = useState(false);
  return (
    <span className="id-chip">
      <span className="id-name">{id.name}</span>
      <code>{id.value}</code>
      <button
        type="button"
        className="icon-button"
        aria-label={`Copy ${id.name}`}
        title={copied ? "Copied" : "Copy"}
        onClick={(event) => {
          event.stopPropagation();
          void navigator.clipboard?.writeText(id.value).then(() => {
            setCopied(true);
            window.setTimeout(() => setCopied(false), 1500);
          });
        }}
      >
        <CopyIcon />
      </button>
    </span>
  );
}

/** A KQL query or tool call, with the case's IDs marked so the engineer sees which ones it filters on. */
export function QueryBlock({ query, highlight }: { query: string; highlight: readonly string[] }) {
  const values = highlight.filter((v) => v.length >= 4);
  if (values.length === 0) return <pre className="query-block">{query}</pre>;
  const pattern = new RegExp(`(${values.map((v) => v.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")).join("|")})`, "g");
  return (
    <pre className="query-block">
      {query.split(pattern).map((part, i) => (values.includes(part) ? <mark key={i}>{part}</mark> : <span key={i}>{part}</span>))}
    </pre>
  );
}

export function formatTime(iso: string | null, withDate = false): string {
  if (!iso) return "";
  const date = new Date(iso);
  const time = date.toISOString().slice(11, 16);
  return withDate ? `${date.toISOString().slice(0, 10)} ${time}` : time;
}

/** A cell of a result table as text. */
export function cellText(cell: unknown): string {
  if (cell === null || cell === undefined) return "";
  if (typeof cell === "object") return JSON.stringify(cell);
  return String(cell);
}

/** True when a role name belongs to the service, ignoring case, dots and dashes and the MK prefix. */
export function sameService(role: string, service: string | null): boolean {
  if (!service) return false;
  const plain = (text: string) => text.toLowerCase().replace(/[^a-z0-9]/g, "");
  const name = plain(service.replace(/^mk\./i, ""));
  return name.length > 0 && plain(role).includes(name);
}
