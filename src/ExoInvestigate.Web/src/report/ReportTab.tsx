import { ArrowDownIcon, ArrowUpIcon, CheckIcon, Dialog, RichText, useBusy } from "@exo/ui";
import { useState, type ReactNode } from "react";
import { api } from "../api/client";
import type { InsightsThread, Investigation, NextStep, ReportPreview } from "../api/types";
import { Anchored } from "../investigation/Anchored";
import { StatusChip, StrengthChip } from "../investigation/parts";

const sections: [string, string, string][] = [
  ["summary", "Summary", "One or two sentences: what happened and why."],
  ["rootCause", "Root cause", "Why it failed."],
  ["impact", "Impact", "Severity, what the customer saw, and any data left wrong."],
  ["resolution", "Resolution", "What fixes this case, and what stops it happening again."],
];

interface ReportTabProps {
  investigation: Investigation;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  readOnly: boolean;
  onError: (message: string) => void;
  onFinish: () => void;
}

/**
 * The live report: the findings the engineer keeps, in the order the story reads, with the agent's written sections.
 * It is built while the investigation runs, not at the end.
 */
export function ReportTab({ investigation, threads, renderThread, readOnly, onError, onFinish }: ReportTabProps) {
  const [preview, setPreview] = useState<ReportPreview | null>(null);
  const report = investigation.report;
  const inReport = report.order.map((id) => investigation.findings.find((f) => f.id === id)).filter((f) => f !== undefined);
  const notIn = investigation.findings.filter((f) => !f.inReport);
  const finished = report.outcome !== null;
  const attempt = async (what: string, action: () => Promise<unknown>) => {
    try {
      await action();
    } catch (error) {
      onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
    }
  };
  const move = (index: number, by: number) => {
    const order = [...report.order];
    const [moved] = order.splice(index, 1);
    order.splice(index + by, 0, moved!);
    void attempt("reorder the report", () => api.reorderReport(investigation.id, order));
  };

  return (
    <div className="report">
      {finished && (
        <div className={`status-banner level-done`} role="status">
          <strong>Finished: {report.outcome === "inconclusive" ? "inconclusive" : "root cause found"}</strong>
          <span>
            The redacted report is saved at <code>{report.reportFile}</code>
          </span>
          <span className="spacer" />
          {!readOnly && (
            <button title="Open the investigation again, so the agent can go on" type="button" className="secondary" onClick={() => void attempt("reopen the investigation", () => api.reopen(investigation.id))}>
              Reopen
            </button>
          )}
        </div>
      )}
      <div className="report-head">
        <h1>{investigation.title}</h1>
        <span className="spacer" />
        <button title="See the report as it will be exported, redacted"
          type="button"
          className="secondary"
          onClick={() => void attempt("read the export", async () => setPreview(await api.getReport(investigation.id, false, false)))}
        >
          Preview the export
        </button>
      </div>
      <p className="hint">
        The report is the set of findings you keep. Confirmed findings join it; open and rejected ones go in only if you choose. The agent cannot see the
        chat from here, so only what it sends shows.
      </p>
      <Section investigation={investigation} section={sections[0]!} threads={threads} renderThread={renderThread} readOnly={readOnly || finished} onError={onError} />
      <Section investigation={investigation} section={sections[1]!} threads={threads} renderThread={renderThread} readOnly={readOnly || finished} onError={onError} />
      <section className="card" aria-label="Findings in the report">
        <h2>Evidence · findings in the report</h2>
        {inReport.length === 0 && <p className="hint">No finding is in the report yet. Confirm a finding, or add one below.</p>}
        <ol className="report-findings">
          {inReport.map((finding, i) => (
            <li key={finding.id} className={`report-finding status-${finding.status}`}>
              <div className="report-finding-head">
                <span className="report-number">{i + 1}.</span>
                <span className="report-statement">{finding.statement}</span>
                <span className="spacer" />
                <StatusChip status={finding.status} />
                <StrengthChip strength={finding.strength} label={finding.strengthLabel} title={finding.weak} />
                {!readOnly && !finished && (
                  <>
                    <button title="Move this finding up in the report" type="button" className="icon-button" aria-label={`Move up: ${finding.statement}`} disabled={i === 0} onClick={() => move(i, -1)}>
                      <ArrowUpIcon />
                    </button>
                    <button title="Move this finding down in the report"
                      type="button"
                      className="icon-button"
                      aria-label={`Move down: ${finding.statement}`}
                      disabled={i === inReport.length - 1}
                      onClick={() => move(i, 1)}
                    >
                      <ArrowDownIcon />
                    </button>
                    <button title="Take this finding out of the report"
                      type="button"
                      className="link-button"
                      onClick={() => void attempt("take the finding out", () => api.decideFinding(finding.id, { inReport: false }))}
                    >
                      Remove
                    </button>
                  </>
                )}
              </div>
              {finding.explanation && <RichText text={finding.explanation} />}
            </li>
          ))}
        </ol>
        {notIn.length > 0 && !readOnly && !finished && (
          <details className="not-in-report">
            <summary>Findings not in the report · {notIn.length}</summary>
            <ul>
              {notIn.map((finding) => (
                <li key={finding.id}>
                  <StatusChip status={finding.status} /> {finding.statement}{" "}
                  <button title="Put this finding in the report" type="button" className="link-button" onClick={() => void attempt("add the finding", () => api.decideFinding(finding.id, { inReport: true }))}>
                    Add
                  </button>
                </li>
              ))}
            </ul>
          </details>
        )}
      </section>
      <Section investigation={investigation} section={sections[2]!} threads={threads} renderThread={renderThread} readOnly={readOnly || finished} onError={onError} />
      <Section investigation={investigation} section={sections[3]!} threads={threads} renderThread={renderThread} readOnly={readOnly || finished} onError={onError} />
      <NextSteps investigation={investigation} readOnly={readOnly} onError={onError} />
      {!finished && !readOnly && (
        <div className="report-finish">
          <button title="Write the outcome, export the report and close the investigation" type="button" className="finish" onClick={onFinish}>
            <CheckIcon /> Finish investigation
          </button>
        </div>
      )}
      {preview && (
        <Dialog title="The report as it exports" onClose={() => setPreview(null)} className="report-preview">
          <p className="hint">
            Redacted {preview.redacted} values that looked like emails, phone numbers or ID numbers. Names are not found: check before you share it.
          </p>
          <div className="report-markdown">
            <RichText text={preview.markdown} />
          </div>
        </Dialog>
      )}
    </div>
  );
}

interface SectionProps {
  investigation: Investigation;
  section: [string, string, string];
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  readOnly: boolean;
  onError: (message: string) => void;
}

function Section({ investigation, section: [key, title, help], threads, renderThread, readOnly, onError }: SectionProps) {
  const text = investigation.report.sections[key] ?? "";
  const [editing, setEditing] = useState<string | null>(null);
  const [saving, runSave] = useBusy();
  return (
    <Anchored
      contextId={investigation.id}
      itemType="report-section"
      itemRef={`${investigation.id}/${key}`}
      anchor={{ title: `Report: ${title}`, subtitle: investigation.title, detail: text.slice(0, 300) || null }}
      label={`the report's ${title}`}
      threads={threads}
      renderThread={renderThread}
      className="card report-section"
    >
      <div className="card-head">
        <h2>{title}</h2>
        <span className="spacer" />
        {!readOnly && editing === null && (
          <button title="Change this section of the report" type="button" className="link-button" onClick={() => setEditing(text)}>
            Edit
          </button>
        )}
      </div>
      {editing !== null ? (
        <div className="section-editor">
          <textarea aria-label={`Edit ${title}`} value={editing} onChange={(e) => setEditing(e.target.value)} rows={5} />
          <div className="section-editor-actions">
            <button title="Keep the section as it was" type="button" className="link-button" onClick={() => setEditing(null)}>
              Cancel
            </button>
            <button title="Save the section"
              type="button"
              className="primary"
              disabled={saving}
              onClick={() =>
                void runSave(async () => {
                  try {
                    await api.setSection(investigation.id, key, editing);
                    setEditing(null);
                  } catch (error) {
                    onError(`Could not save ${title}. ${error instanceof Error ? error.message : String(error)}`);
                  }
                })
              }
            >
              Save
            </button>
          </div>
        </div>
      ) : text ? (
        <RichText text={text} />
      ) : (
        <p className="hint">{help} The agent writes it; you can edit it.</p>
      )}
    </Anchored>
  );
}

function NextSteps({ investigation, readOnly, onError }: { investigation: Investigation; readOnly: boolean; onError: (message: string) => void }) {
  const [text, setText] = useState("");
  const attempt = async (what: string, action: () => Promise<unknown>) => {
    try {
      await action();
    } catch (error) {
      onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
    }
  };
  const label = (step: NextStep) =>
    step.done ? "Done" : step.changesThings ? (step.confirmed ? "Confirmed, the agent does it" : "Needs your confirm") : "Runs on its own";
  return (
    <section className="card next-steps" aria-label="Next steps">
      <h2>Next steps</h2>
      <p className="hint">Steps that change things, such as updating the work item or saving the report to the repo, wait for your confirm.</p>
      {investigation.nextSteps.length === 0 && <p className="hint">The agent proposes them when you finish.</p>}
      <ul className="follow-up-list">
        {investigation.nextSteps.map((step) => (
          <li key={step.id} className={`follow-up${step.changesThings && !step.confirmed && !step.done ? " needs-confirm" : ""}${step.done ? " done" : ""}`}>
            <span className="follow-up-text">{step.text}</span>
            {step.doneNote && <span className="hint"> · {step.doneNote}</span>}
            <span className="spacer" />
            <span className="follow-up-state">{label(step)}</span>
            {!readOnly && step.changesThings && !step.confirmed && !step.done && (
              <button title="Let the agent take this step" type="button" className="finish small" onClick={() => void attempt("confirm the step", () => api.updateNextStep(investigation.id, step.id, { confirmed: true }))}>
                Confirm
              </button>
            )}
            {!readOnly && !step.done && (
              <button title="Remove this step" type="button" className="link-button" onClick={() => void attempt("remove the step", () => api.removeNextStep(investigation.id, step.id))}>
                Remove
              </button>
            )}
          </li>
        ))}
      </ul>
      {!readOnly && (
        <form
          className="add-follow-up"
          onSubmit={(event) => {
            event.preventDefault();
            if (!text.trim()) return;
            void attempt("add the step", async () => {
              await api.addNextStep(investigation.id, text.trim(), true);
              setText("");
            });
          }}
        >
          <input aria-label="Add a next step" placeholder="Add a next step for the agent" value={text} onChange={(e) => setText(e.target.value)} />
          <button title="Add the step for the agent" type="submit" className="secondary" disabled={!text.trim()}>
            Add
          </button>
        </form>
      )}
    </section>
  );
}

interface FinishDialogProps {
  investigation: Investigation;
  onClose: () => void;
  onError: (message: string) => void;
}

/** Finishing writes the redacted report to the investigation's folder; the outcome may be inconclusive, which is a real result. */
export function FinishDialog({ investigation, onClose, onError }: FinishDialogProps) {
  const [outcome, setOutcome] = useState<"resolved" | "inconclusive">(investigation.findings.some((f) => f.status === "confirmed") ? "resolved" : "inconclusive");
  const [includeUnconfirmed, setIncludeUnconfirmed] = useState(false);
  const [includeThreads, setIncludeThreads] = useState(false);
  const [finishing, runFinish] = useBusy();
  const open = investigation.findings.filter((f) => f.status === "open").length;
  return (
    <Dialog title="Finish the investigation" onClose={onClose} className="finish-dialog">
      <fieldset>
        <legend>Outcome</legend>
        <label>
          <input title="The evidence shows why it happened" type="radio" name="outcome" checked={outcome === "resolved"} onChange={() => setOutcome("resolved")} /> Root cause found
        </label>
        <label>
          <input title="The evidence does not show why it happened" type="radio" name="outcome" checked={outcome === "inconclusive"} onChange={() => setOutcome("inconclusive")} /> Inconclusive: the evidence is not
          enough
        </label>
      </fieldset>
      <label>
        <input title="Also export the findings you did not confirm" type="checkbox" checked={includeUnconfirmed} onChange={(e) => setIncludeUnconfirmed(e.target.checked)} /> Also put open, inconclusive and rejected
        findings of the report in the export
      </label>
      <label>
        <input title="Add every thread at the end of the export" type="checkbox" checked={includeThreads} onChange={(e) => setIncludeThreads(e.target.checked)} /> Add the threads as an appendix
      </label>
      {open > 0 && <p className="warning">{open === 1 ? "1 finding is still open." : `${open} findings are still open.`}</p>}
      <p className="hint">The export is redacted and saved on this machine only, in the investigation's folder. The agent then proposes the next steps.</p>
      <div className="dialog-actions">
        <button title="Close without finishing" type="button" className="link-button" onClick={onClose}>
          Cancel
        </button>
        <button title="Finish: export the report on this machine and close the investigation"
          type="button"
          className="finish"
          disabled={finishing}
          onClick={() =>
            void runFinish(async () => {
              try {
                await api.finish(investigation.id, outcome, includeUnconfirmed, includeThreads);
                onClose();
              } catch (error) {
                onError(`Could not finish. ${error instanceof Error ? error.message : String(error)}`);
              }
            })
          }
        >
          <CheckIcon /> Finish
        </button>
      </div>
    </Dialog>
  );
}
