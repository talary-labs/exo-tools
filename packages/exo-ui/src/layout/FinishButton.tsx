import { useState } from "react";
import { sendJson } from "../api/http";
import { useBusy } from "../lib/useBusy";

/** Tells the tool the developer is done: it ends its open work, sends any drafts, tells the agent and closes the tab. */
export async function finishSession() {
  await sendJson<void>("POST", "/api/finish");
  // Browsers only let a page close a tab it opened itself, so the page stays to show it finished otherwise.
  window.close();
}

interface FinishButtonProps {
  /** What finishing ends, said in the confirm, such as "Stop watching 3 changes". */
  ends: string;
  drafts: number;
  finished: boolean;
  closed: boolean;
  onFinish: () => Promise<void>;
}

/** The Finish button every Exo tool puts in its header; it asks first, then ends the session's work. */
export function FinishButton({ ends, drafts, finished, closed, onFinish }: FinishButtonProps) {
  const [confirming, setConfirming] = useState(false);
  const [busy, run] = useBusy();
  if (closed) return null;
  if (finished) {
    return (
      <span className="finish-state" role="status">
        Finished. Claude is wrapping up.
      </span>
    );
  }

  const question = `${ends}${drafts === 0 ? "" : drafts === 1 ? ", send 1 draft" : `, send ${drafts} drafts`} and finish?`;
  return confirming ? (
    <span className="confirm-inline" role="group" aria-label="Confirm finish">
      {question}
      <button
        type="button"
        className="finish"
        disabled={busy}
        title="End this session's work and tell Claude you are done"
        onClick={() =>
          void run(async () => {
            await onFinish();
            setConfirming(false);
          })
        }
      >
        Finish
      </button>
      <button type="button" className="secondary" title="Keep working" onClick={() => setConfirming(false)}>
        Cancel
      </button>
    </span>
  ) : (
    <button type="button" className="finish" title="End this session's work and tell Claude you are done" onClick={() => setConfirming(true)}>
      Finish
    </button>
  );
}
