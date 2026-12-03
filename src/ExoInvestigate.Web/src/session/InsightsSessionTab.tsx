import { plural, SessionTab, useBusy } from "@exo/ui";
import { useEffect, useState } from "react";
import { api } from "../api/client";
import type { EarlierSession, InvestigationContext } from "../api/types";
import { EnvChip } from "../investigation/parts";

const phases = ["Gather", "Pre-flight", "Query", "Timeline", "Anomalies", "Report", "Next steps"];

interface InsightsSessionTabProps {
  contexts: InvestigationContext[];
  onOpen: (investigationId: string) => void;
  onError: (message: string) => void;
}

/** Every investigation of the session, the ones that need you first, then those earlier sessions hold. */
export function InsightsSessionTab({ contexts, onOpen, onError }: InsightsSessionTabProps) {
  return (
    <>
      <SessionTab
        contexts={contexts}
        kindPlural="investigations"
        emptyText="No investigation yet. Ask the agent to investigate an issue in ExoInvestigate."
        renderBody={(context) => (
          <p className="session-investigation hint">
            <EnvChip environment={context.environment} /> Phase {context.phase}, {phases[context.phase - 1]?.toLowerCase()} · {plural(context.cases, "case", "cases")} ·{" "}
            {context.findings} findings, {context.confirmed} confirmed · {context.evidence} evidence
          </p>
        )}
        renderActions={(context) => (
          <button title="Open this investigation" type="button" className="secondary" onClick={() => onOpen(context.id)}>
            Open
          </button>
        )}
      />
      <EarlierInvestigations onOpen={onOpen} onError={onError} />
    </>
  );
}

/** Investigations that earlier Claude sessions hold, read once when the tab opens. */
function EarlierInvestigations({ onOpen, onError }: { onOpen: (investigationId: string) => void; onError: (message: string) => void }) {
  const [sessions, setSessions] = useState<EarlierSession[]>([]);
  const [busy, run] = useBusy();
  useEffect(() => {
    let current = true;
    api.getEarlier().then(
      (found) => current && setSessions(found),
      () => current && setSessions([]),
    );
    return () => {
      current = false;
    };
  }, []);

  const items = sessions.flatMap((session) => session.investigations.map((investigation) => ({ session, investigation })));
  if (items.length === 0) return null;
  return (
    <section className="earlier-sessions" aria-label="Investigations from earlier sessions">
      <h2>From earlier sessions</h2>
      <ul>
        {items.map(({ session, investigation }) => (
          <li key={investigation.id} className="earlier-investigation">
            <span>
              <strong>{investigation.title}</strong>
              <span className="hint">
                {" "}
                · {investigation.finished ? "finished" : `phase ${investigation.phase}`} · last changed {new Date(session.lastChanged).toLocaleString()}
              </span>
            </span>
            <button
              type="button"
              className="secondary"
              disabled={busy || session.running}
              title={session.running ? "Another Claude session still has it open" : "Move this investigation, with its threads, into this session and open it"}
              onClick={() =>
                void run(async () => {
                  try {
                    const opened = await api.bringIn(investigation.id);
                    setSessions((all) => all.map((s) => ({ ...s, investigations: s.investigations.filter((i) => i.id !== investigation.id) })));
                    onOpen(opened.id);
                  } catch (error) {
                    onError(error instanceof Error ? error.message : String(error));
                  }
                })
              }
            >
              Open here
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}
