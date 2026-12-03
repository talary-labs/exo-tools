import type { ExoComment, ExoThread } from "./types";

/** A thread on the Conversation tab with the comment it shows. */
export interface ConversationItem<TThread extends ExoThread = ExoThread> {
  thread: TThread;
  comment: ExoComment;
}

export interface Conversation<TThread extends ExoThread = ExoThread> {
  /** Every draft not yet sent, one item each. */
  drafts: ConversationItem<TThread>[];
  /** Open threads whose last comment is the developer's, sent and not yet answered. */
  sent: ConversationItem<TThread>[];
  /** Open threads whose last comment is from the agent. */
  waiting: ConversationItem<TThread>[];
  /** Finished threads that the agent replied in, less those dismissed. */
  done: ConversationItem<TThread>[];
}

export interface ConversationRules<TThread extends ExoThread> {
  /** True when the thread is over; resolved threads are over in every tool. */
  isFinished?: (thread: TThread) => boolean;
  /** The order of each section; newest activity first when left out. */
  compare?: (a: TThread, b: TThread) => number;
}

export const hasAgentReply = (thread: ExoThread) => thread.comments.some((c) => c.author.kind === "agent");

/** True when there are threads to show on the Conversation tab. */
export const hasConversation = (threads: readonly ExoThread[]) =>
  threads.some((t) => hasAgentReply(t) || t.comments.some((c) => c.state === "draft" || c.state === "sent"));

const lastActivity = (thread: ExoThread) => thread.comments.at(-1)?.updatedAt ?? "";

/** Newest activity first. */
export const byNewestActivity = (a: ExoThread, b: ExoThread) => {
  const at = lastActivity(a);
  const bt = lastActivity(b);
  return at < bt ? 1 : at > bt ? -1 : 0;
};

/** The sections of the Conversation tab. */
export function conversationOf<TThread extends ExoThread>(
  threads: readonly TThread[],
  { isFinished = (thread) => thread.resolved, compare = byNewestActivity }: ConversationRules<TThread> = {},
): Conversation<TThread> {
  const ordered = [...threads].sort(compare);
  const drafts = ordered.flatMap((thread) =>
    thread.comments.filter((c) => c.state === "draft").map((comment) => ({ thread, comment })),
  );
  const sent: ConversationItem<TThread>[] = [];
  const waiting: ConversationItem<TThread>[] = [];
  const done: ConversationItem<TThread>[] = [];
  for (const thread of ordered) {
    const last = thread.comments.at(-1);
    if (last === undefined) continue;
    if (isFinished(thread)) {
      if (hasAgentReply(thread) && !thread.dismissed) done.push({ thread, comment: last });
    } else if (last.author.kind === "agent") {
      waiting.push({ thread, comment: last });
    } else if (last.state === "sent") {
      sent.push({ thread, comment: last });
    }
  }
  return { drafts, sent, waiting, done };
}

export const draftCount = (threads: readonly ExoThread[]) =>
  threads.reduce((sum, t) => sum + t.comments.filter((c) => c.state === "draft").length, 0);
