import { newThreadEditorKey, useConversation } from "@exo/ui";
import { useEffect, useState } from "react";
import { api } from "../api/client";
import type { Cell, Evidence, InsightsThread } from "../api/types";
import type { InsightsConversation } from "../conversation/useInsightsConversation";
import { cellText, EnvChip, formatTime } from "./parts";

interface AccountStateProps {
  contextId: string;
  /** The state reads, each replayed up to an event or to the end. */
  states: readonly Evidence[];
  /** The event the timeline's line stands at; null for the latest state. */
  eventNumber: number | null;
  streamLabel: string;
}

/**
 * The account as the service computed it, quoted as returned and never recalculated. At a stream event with no
 * state read yet, it asks the agent for one.
 */
export function AccountState({ contextId, states, eventNumber, streamLabel }: AccountStateProps) {
  const conversation = useConversation<InsightsThread>() as InsightsConversation;
  const state = pick(states, eventNumber);
  const [rows, setRows] = useState<Cell[][]>([]);
  useEffect(() => {
    if (!state) return;
    let current = true;
    api
      .getRows(state.id, 0, 200)
      .then((page) => current && setRows(page.rows))
      .catch(() => undefined);
    return () => {
      current = false;
    };
  }, [state?.id]);

  const askKey = `timeline-event:state-${eventNumber ?? "latest"}`;
  const exact = state && (eventNumber === null || state.upToEventNumber === eventNumber);
  return (
    <section className="card side-card" aria-label="Account state">
      <h3 className="side-title">{eventNumber === null ? "Account state" : `Account at event #${eventNumber}`}</h3>
      {state ? (
        <>
          <p className="hint">
            Quoted from {state.tool ?? "the service"}
            {state.upToEventNumber !== null ? ` with upToEventNumber: ${state.upToEventNumber}` : ""}. Not recalculated. <EnvChip environment={state.environment} />
            {state.asAt && ` · as at ${formatTime(state.asAt, true)}`}
          </p>
          <dl className="facts state-facts">
            {rows.map((row, i) => (
              <div key={i}>
                <dt>{cellText(row[0])}</dt>
                <dd>
                  <code>{cellText(row[1])}</code>
                </dd>
              </div>
            ))}
          </dl>
        </>
      ) : (
        <p className="hint">No state read yet. The agent reads it with get_state through the gateway.</p>
      )}
      {eventNumber !== null && !exact && (
        <button title="Start a thread that asks the agent to read the state after this event"
          type="button"
          className="secondary wide"
          onClick={() => conversation.openEditor(newThreadEditorKey(askKey), `Show the state of ${streamLabel} after event #${eventNumber}.`)}
        >
          Ask the agent for the state at #{eventNumber}
        </button>
      )}
      <AskEditor contextId={contextId} anchorKey={askKey} eventNumber={eventNumber} streamLabel={streamLabel} />
    </section>
  );
}

/** The new thread that asks for a state, under the panel once the button opened it. */
function AskEditor({ contextId, anchorKey, eventNumber, streamLabel }: { contextId: string; anchorKey: string; eventNumber: number | null; streamLabel: string }) {
  const conversation = useConversation<InsightsThread>() as InsightsConversation;
  const key = newThreadEditorKey(anchorKey);
  if (!(key in conversation.editors)) return null;
  const text = conversation.editors[key] ?? "";
  return (
    <div className="ask-state">
      <textarea aria-label="Ask the agent" value={text} onChange={(e) => conversation.setEditorText(key, e.target.value)} />
      <div className="ask-state-actions">
        <button title="Close the question without sending it" type="button" className="link-button" onClick={() => conversation.closeEditor(key)}>
          Cancel
        </button>
        <button title="Save the question as a draft for the agent"
          type="button"
          className="primary"
          onClick={() =>
            void conversation
              .startThread({
                contextId,
                itemType: "timeline-event",
                itemRef: anchorKey.slice("timeline-event:".length),
                anchor: { title: `${streamLabel} at event #${eventNumber ?? "latest"}`, subtitle: "Account state", detail: null },
                body: text,
              })
              .then((saved) => saved && conversation.closeEditor(key))
          }
        >
          Save draft
        </button>
      </div>
    </div>
  );
}

/** The state read at the event, or the nearest one before it; the latest when no event is chosen. */
function pick(states: readonly Evidence[], eventNumber: number | null): Evidence | null {
  const done = states.filter((s) => s.status === "done");
  if (eventNumber === null) return done.find((s) => s.upToEventNumber === null) ?? done.at(-1) ?? null;
  const before = done.filter((s) => s.upToEventNumber !== null && s.upToEventNumber <= eventNumber);
  return before.sort((a, b) => b.upToEventNumber! - a.upToEventNumber!)[0] ?? null;
}
