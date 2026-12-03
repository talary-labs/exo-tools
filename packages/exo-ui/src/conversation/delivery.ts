import type { ExoThread } from "./types";

export type DeliveryKind = "waiting-for-agent" | "agent-has-it";

export interface Delivery {
  kind: DeliveryKind;
  text: string;
}

/**
 * Where the developer's last sent comment is: still waiting for the agent to take it, or taken. Null when the last
 * comment is not a sent comment from the developer, or the tool does not track delivery per comment.
 */
export function deliveryOf(thread: ExoThread): Delivery | null {
  const last = thread.comments.at(-1);
  if (last === undefined || last.state !== "sent" || last.author.kind !== "developer" || last.delivered === undefined) return null;
  return last.delivered
    ? { kind: "agent-has-it", text: "Agent has it" }
    : { kind: "waiting-for-agent", text: "Waiting for the agent" };
}
