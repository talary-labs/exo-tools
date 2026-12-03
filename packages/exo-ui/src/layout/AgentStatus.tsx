import type { ExoThread } from "../conversation/types";
import { StatusExplainer } from "./StatusExplainer";

/** What the agent is doing, most important first. */
export type AgentActivityKind = "closed" | "waiting" | "working" | "sent" | "idle";

/** Every agent status a tool can show, with what it means, in the order the panel lists them. */
export const agentStatusMeanings: { kind: AgentActivityKind; label: string; meaning: string }[] = [
  {
    kind: "closed",
    label: "Closed",
    meaning: "The agent closed this work, or another agent session took it over. The page takes no more comments.",
  },
  { kind: "waiting", label: "Agent is waiting", meaning: "The agent is waiting for you. What you send reaches it at once." },
  {
    kind: "working",
    label: "Agent is working",
    meaning: "The agent took what you sent and is working on it. It replies in the threads.",
  },
  { kind: "sent", label: "Sent, not taken yet", meaning: "What you sent waits in a queue. The agent takes it when it next checks." },
  {
    kind: "idle",
    label: "Agent is not waiting",
    meaning: "The agent is not waiting now. It may be busy with other work. What you send waits until it next checks.",
  },
];

/** The status for tools whose sent comments say whether the agent took them. */
export function agentActivity({ closed, waiting, threads }: { closed: boolean; waiting: boolean; threads: readonly ExoThread[] }): AgentActivityKind {
  if (closed) return "closed";
  if (waiting) return "waiting";
  const lastSent = threads
    .map((thread) => thread.comments.at(-1))
    .filter((comment) => comment !== undefined && comment.state === "sent" && comment.author.kind === "developer");
  if (lastSent.some((comment) => comment!.delivered === true)) return "working";
  if (lastSent.some((comment) => comment!.delivered === false)) return "sent";
  return "idle";
}

interface AgentStatusProps {
  kind: AgentActivityKind;
  /** Names what was closed, such as "Review closed"; the other values always read the same. */
  closedLabel?: string;
}

/** The agent's status in the header, which opens a panel saying what each value means. */
export function AgentStatus({ kind, closedLabel = "Closed" }: AgentStatusProps) {
  const label = (k: AgentActivityKind, text: string) => (k === "closed" ? closedLabel : text);
  const current = agentStatusMeanings.find((m) => m.kind === kind)!;
  const text = label(kind, current.label);
  return (
    <>
      <StatusExplainer
        title="Agent status"
        className={`activity activity-${kind}`}
        meanings={agentStatusMeanings.map((m) => ({ label: label(m.kind, m.label), meaning: m.meaning, current: m.kind === kind }))}
      >
        <span className="activity-dot" aria-hidden />
        {text}
      </StatusExplainer>
      <span className="visually-hidden" role="status" aria-label={text}>
        {text}
      </span>
    </>
  );
}
