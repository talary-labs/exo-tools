import { CheckIcon, PlusIcon, useBusy } from "@exo/ui";
import { useState } from "react";
import { api } from "../api/client";
import type { FollowUp, Outcome, Watch } from "../api/types";

const outcomes: { id: Outcome; label: string }[] = [
  { id: "merged", label: "When the pull request merges" },
  { id: "released", label: "When it is released" },
  { id: "failed", label: "When any stage fails" },
  { id: "waitingForApproval", label: "When an approval waits" },
  { id: "stuck", label: "When a stage is stuck" },
];

interface FollowUpsProps {
  watch: Watch;
  readOnly: boolean;
  onChanged: () => Promise<void>;
  onError: (message: string) => void;
}

/**
 * What the agent does for each outcome. The agent proposes; the developer confirms or edits. Follow-ups that change
 * things wait for the developer's confirm; reading and reporting run on their own.
 */
export function FollowUps({ watch, readOnly, onChanged, onError }: FollowUpsProps) {
  const [adding, setAdding] = useState(false);
  const run = async (what: string, action: () => Promise<unknown>) => {
    try {
      await action();
      await onChanged();
    } catch (error) {
      onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
    }
  };

  return (
    <section className="follow-ups" id="follow-ups" aria-label="Follow-ups for this change">
      <div className="follow-ups-head">
        <h2>Follow-ups for this change</h2>
        <span className="spacer" />
        {!readOnly && !adding && (
          <button type="button" className="secondary" title="Add something for the agent to do when an outcome happens" onClick={() => setAdding(true)}>
            <PlusIcon />
            Add follow-up
          </button>
        )}
      </div>
      {watch.followUps.length === 0 && !adding && (
        <p className="hint">No follow-ups yet. Ask the agent to propose them, for example "close the task and raise the next pull request when it is released".</p>
      )}
      {outcomes.map(({ id, label }) => {
        const items = watch.followUps.filter((f) => f.outcome === id);
        if (items.length === 0) return null;
        return (
          <div key={id} className="follow-up-group">
            <h3>{label}</h3>
            <ul>
              {items.map((followUp) => (
                <FollowUpItem
                  key={followUp.id}
                  watchId={watch.id}
                  followUp={followUp}
                  readOnly={readOnly}
                  run={run}
                />
              ))}
            </ul>
          </div>
        );
      })}
      {adding && !readOnly && <NewFollowUp onCancel={() => setAdding(false)} onSave={(outcome, text, changesThings) => run("add the follow-up", async () => {
        await api.addFollowUp(watch.id, outcome, text, changesThings);
        setAdding(false);
      })} />}
    </section>
  );
}

interface FollowUpItemProps {
  watchId: string;
  followUp: FollowUp;
  readOnly: boolean;
  run: (what: string, action: () => Promise<unknown>) => Promise<void>;
}

function FollowUpItem({ watchId, followUp, readOnly, run }: FollowUpItemProps) {
  const [wording, setEditing] = useState<string | null>(null);
  const editing = readOnly ? null : wording;
  const [busy, act] = useBusy();
  const status = followUp.done
    ? { className: "done", text: followUp.doneNote ? `Done: ${followUp.doneNote}` : "Done" }
    : followUp.mayRun
      ? followUp.changesThings
        ? { className: "confirmed", text: "Confirmed" }
        : { className: "on-its-own", text: "Runs on its own" }
      : { className: "needs-confirm", text: "Needs your confirm" };

  return (
    <li className={`follow-up status-${status.className}`}>
      {editing === null ? (
        <span className="follow-up-text">{followUp.text}</span>
      ) : (
        <input className="follow-up-input" aria-label="Follow-up" title="What the agent does when the outcome happens" value={editing} onChange={(e) => setEditing(e.target.value)} autoFocus />
      )}
      <span className={`follow-up-status ${status.className}`}>{status.text}</span>
      {followUp.proposedBy === "agent" && <span className="author-badge author-agent">Agent</span>}
      <span className="spacer" />
      {!readOnly && !followUp.done && editing === null && (
        <>
          {!followUp.mayRun && (
            <button
              type="button"
              className="finish"
              disabled={busy}
              title="Let the agent do this when the outcome happens"
              onClick={() => void act(() => run("confirm the follow-up", () => api.updateFollowUp(watchId, followUp.id, { confirmed: true })))}
            >
              <CheckIcon />
              Confirm
            </button>
          )}
          {followUp.changesThings && followUp.confirmed && (
            <button
              type="button"
              className="link-button"
              disabled={busy}
              title="Take the confirm back, so the agent waits for it again"
              onClick={() => void act(() => run("withdraw the confirm", () => api.updateFollowUp(watchId, followUp.id, { confirmed: false })))}
            >
              Not now
            </button>
          )}
          <button type="button" className="link-button" title="Change what the agent does" onClick={() => setEditing(followUp.text)}>
            Edit
          </button>
          <button
            type="button"
            className="link-button danger"
            disabled={busy}
            title="Remove this follow-up"
            onClick={() => void act(() => run("remove the follow-up", () => api.removeFollowUp(watchId, followUp.id)))}
          >
            Remove
          </button>
        </>
      )}
      {editing !== null && (
        <>
          <button
            type="button"
            className="primary"
            disabled={busy || editing.trim() === ""}
            title="Save the new wording"
            onClick={() =>
              void act(() =>
                run("save the follow-up", async () => {
                  await api.updateFollowUp(watchId, followUp.id, { text: editing });
                  setEditing(null);
                }),
              )
            }
          >
            Save
          </button>
          <button type="button" className="secondary" title="Keep the wording as it was" onClick={() => setEditing(null)}>
            Cancel
          </button>
        </>
      )}
    </li>
  );
}

/** What the engineer adds counts as confirmed, so the form does not ask whether it changes things. */
function NewFollowUp({ onSave, onCancel }: { onSave: (outcome: Outcome, text: string, changesThings: boolean) => Promise<void>; onCancel: () => void }) {
  const [outcome, setOutcome] = useState<Outcome>("released");
  const [text, setText] = useState("");
  const [busy, act] = useBusy();
  return (
    <div className="new-follow-up">
      <select aria-label="Outcome" title="When the agent does it" value={outcome} onChange={(e) => setOutcome(e.target.value as Outcome)}>
        {outcomes.map((o) => (
          <option key={o.id} value={o.id}>
            {o.label}
          </option>
        ))}
      </select>
      <input aria-label="What the agent does" placeholder="For example: close task 1234" value={text} onChange={(e) => setText(e.target.value)} />
      <button type="button" className="primary" disabled={busy || text.trim() === ""} title="Add the follow-up; it counts as confirmed" onClick={() => void act(() => onSave(outcome, text.trim(), true))}>
        Add
      </button>
      <button type="button" className="secondary" title="Close the form without adding" onClick={onCancel}>
        Cancel
      </button>
    </div>
  );
}
