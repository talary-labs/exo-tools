import { CheckIcon, useBusy } from "@exo/ui";
import type { ReactNode } from "react";
import { api } from "../api/client";
import type { InsightsThread, Investigation } from "../api/types";
import { Anchored } from "./Anchored";
import { EnvChip, formatTime } from "./parts";

interface ScopeCardProps {
  investigation: Investigation;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  readOnly: boolean;
  onError: (message: string) => void;
}

/** The pre-flight card: what the investigation will read. Nothing runs until the engineer confirms it, here or in the chat. */
export function ScopeCard({ investigation, threads, renderThread, readOnly, onError }: ScopeCardProps) {
  const [confirming, runConfirm] = useBusy();
  const scope = investigation.scope;
  if (scope.preflight === null) {
    return (
      <section className="card scope-card waiting-for-agent">
        <h2>Pre-flight</h2>
        <p className="hint">The agent has not stated the scope yet: the environment, the service, the ID and the time range.</p>
      </section>
    );
  }

  const waiting = scope.preflight === "waiting";
  return (
    <Anchored
      contextId={investigation.id}
      itemType="scope"
      itemRef={investigation.id}
      anchor={{ title: "Pre-flight scope", subtitle: investigation.title, detail: null }}
      label="the scope"
      threads={threads}
      renderThread={renderThread}
      className={`card scope-card${waiting ? " needs-you" : " confirmed"}`}
    >
      <div className="card-head">
        <h2>{waiting ? "Confirm the scope before anything runs" : "Pre-flight confirmed"}</h2>
        <span className="spacer" />
        {!waiting && scope.confirmedAt && (
          <span className="hint">
            {formatTime(scope.confirmedAt)} · {scope.confirmedHow === "page" ? "on the page" : scope.confirmedHow}
          </span>
        )}
      </div>
      <dl className="facts scope-facts">
        <div>
          <dt>Environment</dt>
          <dd>
            <EnvChip environment={scope.environment} />
          </dd>
        </div>
        {scope.service && (
          <div>
            <dt>Service</dt>
            <dd>
              <code>{scope.service}</code>
            </dd>
          </div>
        )}
        {scope.streamId && (
          <div>
            <dt>ID</dt>
            <dd>
              <code>{scope.streamId}</code>
            </dd>
          </div>
        )}
        {scope.relatedIds.length > 0 && (
          <div>
            <dt>Related IDs</dt>
            <dd>
              {scope.relatedIds.map((id) => (
                <span key={id.value} className="related-id">
                  {id.name} <code>{id.value}</code>
                </span>
              ))}
            </dd>
          </div>
        )}
        <div>
          <dt>Time range</dt>
          <dd>
            {scope.timeLabel}
            {scope.rung < 3 && <span className="hint"> · rung {scope.rung} of 3: if empty, 7 days next, then you choose</span>}
          </dd>
        </div>
        {scope.targetLabel && (
          <div>
            <dt>Queries run on</dt>
            <dd>{scope.targetLabel}</dd>
          </div>
        )}
      </dl>
      {scope.notes.length > 0 && (
        <ul className="scope-notes">
          {scope.notes.map((note) => (
            <li key={note}>{note}</li>
          ))}
        </ul>
      )}
      {waiting && !readOnly && (
        <div className="scope-actions">
          <span className="hint">Nothing runs until you confirm. You can also confirm in the chat, or start a thread to change it.</span>
          <span className="spacer" />
          <button title="Confirm the scope; the agent may start reading telemetry"
            type="button"
            className="finish"
            disabled={confirming}
            onClick={() =>
              void runConfirm(async () => {
                try {
                  await api.confirmScope(investigation.id, scope.version);
                } catch (error) {
                  onError(`Could not confirm the scope. ${error instanceof Error ? error.message : String(error)}`);
                }
              })
            }
          >
            <CheckIcon /> Confirm scope
          </button>
        </div>
      )}
    </Anchored>
  );
}
