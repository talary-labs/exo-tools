import type { Thread, ThreadComment } from "../api/types";
import { isAzureDevOps, isClosedStatus } from "../azureDevOps/azureDevOps";

/** A thread on the Conversation tab with the comment it shows. */
export interface ConversationItem {
  thread: Thread;
  comment: ThreadComment;
}

export interface Conversation {
  /** Every draft not yet sent, one item each. */
  drafts: ConversationItem[];
  /** Open threads whose last comment is the developer's, sent and not yet answered. */
  sent: ConversationItem[];
  /** Open threads whose last comment is from the agent. */
  waiting: ConversationItem[];
  /** Threads resolved in ExoCode or closed in Azure DevOps that the agent replied in, less those dismissed unless shown. */
  done: ConversationItem[];
  /** Done threads the developer dismissed, shown or not. */
  dismissedCount: number;
}

const hasAgentReply = (thread: Thread) => thread.comments.some((c) => c.author.kind === "agent");

/** Resolved in ExoCode or closed in Azure DevOps: the threads the developer can dismiss. */
export const isFinished = (thread: Thread) => thread.resolved || (isAzureDevOps(thread) && isClosedStatus(thread.adoStatus));

/** The threads the code views show: dismissed ones only when the developer asks for them. */
export const shownThreads = (threads: Thread[], showDismissed: boolean) =>
  showDismissed ? threads : threads.filter((thread) => !thread.dismissed);

/** True when the review has threads to show on the Conversation tab. */
export const hasConversation = (threads: Thread[]) =>
  threads.some((t) => hasAgentReply(t) || t.comments.some((c) => c.state === "draft" || c.state === "sent"));

/** The threads of the Conversation tab: drafts in file order, the other sections newest activity first. */
export function conversationOf(threads: Thread[], showDismissed = false): Conversation {
  const drafts = [...threads].sort(byLocation).flatMap((thread) =>
    thread.comments.filter((c) => c.state === "draft").map((comment) => ({ thread, comment })),
  );
  const sent: ConversationItem[] = [];
  const waiting: ConversationItem[] = [];
  const done: ConversationItem[] = [];
  let dismissedCount = 0;
  for (const thread of [...threads].sort(byNewestActivity)) {
    const last = thread.comments.at(-1);
    if (last === undefined) continue;
    if (isFinished(thread)) {
      if (!hasAgentReply(thread)) continue;
      if (thread.dismissed) dismissedCount++;
      if (showDismissed || !thread.dismissed) done.push({ thread, comment: last });
    } else if (last.author.kind === "agent") {
      waiting.push({ thread, comment: last });
    } else if (last.state === "sent") {
      sent.push({ thread, comment: last });
    }
  }
  return { drafts, sent, waiting, done, dismissedCount };
}

const lastActivity = (thread: Thread) => thread.comments.at(-1)?.updatedAt ?? "";

function byNewestActivity(a: Thread, b: Thread): number {
  const at = lastActivity(a);
  const bt = lastActivity(b);
  return at < bt ? 1 : at > bt ? -1 : 0;
}

const startLine = (thread: Thread) => thread.startLine ?? thread.anchor?.startLine ?? 0;

function byLocation(a: Thread, b: Thread): number {
  const af = a.file ?? "";
  const bf = b.file ?? "";
  if (af !== bf) return af < bf ? -1 : 1;
  return startLine(a) - startLine(b);
}
