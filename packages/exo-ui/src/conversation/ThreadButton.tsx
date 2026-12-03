import { ClockIcon, CommentIcon, PlusIcon } from "../icons/icons";
import { deliveryOf } from "./delivery";
import type { ExoThread } from "./types";

export type ThreadButtonState = "none" | "threads" | "unread" | "waiting";

export interface ThreadButtonInfo {
  state: ThreadButtonState;
  /** Messages across the anchor's threads. */
  count: number;
}

/**
 * The state the button shows for an anchor's threads: waiting while a sent message is not yet with the agent, unread
 * while the agent's last reply is newer than `seenAt`, else the message count.
 */
export function threadButtonInfo(threads: readonly ExoThread[], seenAt: string | null = null): ThreadButtonInfo {
  const count = threads.reduce((sum, thread) => sum + thread.comments.length, 0);
  if (threads.length === 0) return { state: "none", count: 0 };
  if (threads.some((thread) => deliveryOf(thread)?.kind === "waiting-for-agent")) return { state: "waiting", count };
  const lastAgent = threads
    .flatMap((thread) => thread.comments.filter((c) => c.author.kind === "agent").map((c) => c.createdAt))
    .sort()
    .at(-1);
  if (lastAgent !== undefined && (seenAt === null || lastAgent > seenAt)) return { state: "unread", count };
  return { state: "threads", count };
}

const titles: Record<ThreadButtonState, string> = {
  none: "Start a thread with the agent about this",
  threads: "Show the thread",
  unread: "The agent replied",
  waiting: "Waiting for the agent",
};

interface ThreadButtonProps {
  info: ThreadButtonInfo;
  /** What the anchor is, for the button's label, such as "stage Deploy to Prod". */
  anchorLabel: string;
  onClick: () => void;
}

/**
 * The one button, the same in every tool, that starts or opens a thread on the object it sits on. It sits at the
 * top left of the object, shows on hover or focus, and always shows once the object has a thread.
 */
export function ThreadButton({ info, anchorLabel, onClick }: ThreadButtonProps) {
  return (
    <button
      type="button"
      className={`thread-button thread-button-${info.state}`}
      aria-label={`${titles[info.state]}: ${anchorLabel}`}
      title={titles[info.state]}
      onClick={(event) => {
        event.stopPropagation();
        onClick();
      }}
    >
      <CommentIcon />
      {info.state === "none" && (
        <span className="thread-button-mark" aria-hidden>
          <PlusIcon />
        </span>
      )}
      {info.state !== "none" && <span className="thread-button-count">{info.count}</span>}
      {info.state === "unread" && <span className="thread-button-dot" aria-hidden />}
      {info.state === "waiting" && (
        <span className="thread-button-mark" aria-hidden>
          <ClockIcon />
        </span>
      )}
    </button>
  );
}
