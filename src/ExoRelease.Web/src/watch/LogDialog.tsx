import { Dialog } from "@exo/ui";
import { useEffect, useState } from "react";
import { api } from "../api/client";
import type { StageLog } from "../api/types";

/** The end of a stage's log: its failed step when one failed. */
export function LogDialog({ repoId, stageKey, onClose }: { repoId: string; stageKey: string; onClose: () => void }) {
  const [log, setLog] = useState<StageLog | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let current = true;
    api
      .getStageLog(repoId, stageKey)
      .then((loaded) => current && setLog(loaded))
      .catch((failure: unknown) => current && setError(failure instanceof Error ? failure.message : String(failure)));
    return () => {
      current = false;
    };
  }, [repoId, stageKey]);

  return (
    <Dialog title={log ? `${log.stageName}${log.stepName ? ` · ${log.stepName}` : ""}` : "Log"} onClose={onClose} className="log-dialog">
      {error && <p className="warning">{error}</p>}
      {!log && !error && <p className="hint">Reading the log from Azure DevOps…</p>}
      {log && log.lines.length === 0 && <p className="hint">This stage has no step log yet.</p>}
      {log && log.lines.length > 0 && <pre className="log-lines">{log.lines.join("\n")}</pre>}
    </Dialog>
  );
}
