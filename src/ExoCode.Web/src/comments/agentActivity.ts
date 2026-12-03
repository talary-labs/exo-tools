import type { AgentActivityKind } from "@exo/ui";
import type { AgentStatusEvent } from "../api/types";

export interface AgentState {
  waiting: boolean;
  /** The last batch the agent took, as last reported; undefined until a status event arrives. */
  lastDelivered: string | null | undefined;
  /** The last batch this page sent. */
  lastSent: string | null;
  /** True once the agent took a batch and has not started waiting again. */
  working: boolean;
  /** True from a finish without comments until the next send. */
  finished: boolean;
}

export const initialAgentState = (waiting: boolean): AgentState => ({
  waiting,
  lastDelivered: undefined,
  lastSent: null,
  working: false,
  finished: false,
});

export function onAgentStatus(state: AgentState, event: Pick<AgentStatusEvent, "waiting" | "lastDeliveredBatchId">): AgentState {
  const delivered = event.lastDeliveredBatchId;
  const tookNewBatch =
    !event.waiting &&
    delivered !== null &&
    (delivered === state.lastSent || (state.lastDelivered !== undefined && delivered !== state.lastDelivered));
  return {
    ...state,
    waiting: event.waiting,
    lastDelivered: delivered,
    working: event.waiting || state.finished ? false : tookNewBatch || state.working,
  };
}

/** Records a sent batch; the agent may already have taken it if its status event came first. */
export const onBatchSent = (state: AgentState, batchId: string): AgentState => ({
  ...state,
  lastSent: batchId,
  working: state.lastDelivered === batchId && !state.waiting,
  finished: false,
});

/** Records a finish without comments, which ends any work on comments. */
export const onFinished = (state: AgentState): AgentState => ({ ...state, working: false, finished: true });

/** What the header says about the review loop, as one of the statuses every tool shares. */
export function describeActivity(closed: boolean, agent: AgentState): AgentActivityKind {
  if (closed) return "closed";
  if (agent.waiting) return "waiting";
  if (agent.working) return "working";
  if (agent.lastSent !== null && !taken(agent.lastSent, agent.lastDelivered)) return "sent";
  return "idle";
}

// Batch ids count up with a fixed width, so a later id sorts after an earlier one.
const taken = (batchId: string, lastDelivered: string | null | undefined) => typeof lastDelivered === "string" && lastDelivered >= batchId;
