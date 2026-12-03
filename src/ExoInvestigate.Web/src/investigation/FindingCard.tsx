import { CheckIcon, RichText, useBusy, XIcon } from "@exo/ui";
import type { ReactNode } from "react";
import { api } from "../api/client";
import type { Case, Evidence, Finding, FindingStatus, InsightsThread } from "../api/types";
import { Anchored } from "./Anchored";
import { Chip, StatusChip, StrengthChip } from "./parts";

interface FindingCardProps {
  finding: Finding;
  contextId: string;
  evidence: readonly Evidence[];
  cases: readonly Case[];
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  readOnly: boolean;
  onError: (message: string) => void;
  onOpenEvidence: (evidenceId: string) => void;
  onPoint: () => void;
}

/** One statement with its proof. The engineer, and only the engineer, confirms, rejects or leaves it inconclusive. */
export function FindingCard({ finding, contextId, evidence, cases, threads, renderThread, readOnly, onError, onOpenEvidence, onPoint }: FindingCardProps) {
  const [deciding, runDecide] = useBusy();
  const linked = evidence.filter((e) => finding.evidenceIds.includes(e.id));
  const caseOf = cases.find((c) => c.id === finding.caseId);
  const decide = (change: { status?: FindingStatus; inReport?: boolean }, what: string) =>
    void runDecide(async () => {
      try {
        await api.decideFinding(finding.id, change);
      } catch (error) {
        onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
      }
    });

  return (
    <Anchored
      contextId={contextId}
      itemType="finding"
      itemRef={finding.id}
      anchor={{ title: finding.statement, subtitle: `${finding.status} · ${finding.strengthLabel}`, detail: finding.explanation }}
      label={`finding ${finding.statement}`}
      threads={threads}
      renderThread={renderThread}
      className={`finding-card status-${finding.status}${finding.readyForReview && finding.status === "open" ? " ready" : ""}`}
      onPoint={onPoint}
    >
      <div className="finding-chips">
        <StatusChip status={finding.status} />
        <StrengthChip strength={finding.strength} label={finding.strengthLabel} title={finding.weak} />
        {finding.anomaly && <Chip>{finding.anomaly}</Chip>}
        {caseOf && <Chip className="case-chip">{caseOf.title}</Chip>}
        {finding.authorKind === "developer" && <Chip className="author-you">by you</Chip>}
        {finding.inReport && <Chip className="in-report">in report</Chip>}
      </div>
      <p className="finding-statement">{finding.statement}</p>
      <p className="hint finding-proof">
        {linked.length === 0 ? (
          "No evidence yet: unbacked"
        ) : (
          <>
            {linked.length} evidence:{" "}
            {linked.map((e, i) => (
              <span key={e.id}>
                {i > 0 && ", "}
                <button title="Open this piece of evidence" type="button" className="link-button" onClick={() => onOpenEvidence(e.id)}>
                  {e.title}
                </button>
              </span>
            ))}
          </>
        )}
        {finding.weak && linked.length > 0 && ` · ${finding.weak}`}
      </p>
      {finding.explanation && (
        <div className="finding-explanation">
          <RichText text={finding.explanation} />
        </div>
      )}
      {!readOnly && (
        <div className="finding-actions">
          {finding.readyForReview && finding.status === "open" && <span className="ready-note">The agent asks you to decide</span>}
          <span className="spacer" />
          {finding.status !== "confirmed" && (
            <button title="Confirm the finding; it joins the report" type="button" className="finish small" disabled={deciding} onClick={() => decide({ status: "confirmed" }, "confirm the finding")}>
              <CheckIcon /> Confirm
            </button>
          )}
          {finding.status !== "rejected" && (
            <button title="Reject the finding; the evidence does not back it" type="button" className="secondary" disabled={deciding} onClick={() => decide({ status: "rejected" }, "reject the finding")}>
              <XIcon /> Reject
            </button>
          )}
          {finding.status !== "inconclusive" && (
            <button title="Mark the finding inconclusive; the evidence does not settle it" type="button" className="secondary" disabled={deciding} onClick={() => decide({ status: "inconclusive" }, "mark the finding inconclusive")}>
              Inconclusive
            </button>
          )}
          {finding.status !== "open" && (
            <button title="Open the finding again, so you can decide again" type="button" className="link-button" disabled={deciding} onClick={() => decide({ status: "open" }, "reopen the finding")}>
              Reopen
            </button>
          )}
          <button title={finding.inReport ? "Leave this finding out of the report" : "Put this finding in the report"}
            type="button"
            className="link-button"
            disabled={deciding}
            onClick={() => decide({ inReport: !finding.inReport }, finding.inReport ? "take the finding out of the report" : "add the finding to the report")}
          >
            {finding.inReport ? "Take out of report" : "Add to report"}
          </button>
        </div>
      )}
    </Anchored>
  );
}
