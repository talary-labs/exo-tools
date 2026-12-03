/** Who wrote a comment; tools add their own kinds, such as `azure-devops`. */
export type AuthorKind = "developer" | "agent" | (string & {});

export interface CommentAuthor {
  kind: AuthorKind;
  name: string;
  isBot?: boolean;
}

/** `published` is for comments read from elsewhere, which cannot be edited, deleted or sent. */
export type CommentState = "draft" | "sent" | "published";

/** The comment a thread's first comment answers. */
export interface ReplyTo {
  source: string;
  author: string;
  body: string;
}

export interface ExoComment {
  id: string;
  author: CommentAuthor;
  /** Markdown. */
  body: string;
  state: CommentState;
  createdAt: string;
  updatedAt: string;
  replyTo?: ReplyTo | null;
  /** For a sent comment: true once the agent took it. Left out by tools that only know this per batch. */
  delivered?: boolean;
}

/** What every tool's thread has; tools extend it with what the thread is anchored to. */
export interface ExoThread {
  id: string;
  /** Resolved threads fold to one row and leave the open lists. */
  resolved: boolean;
  /** Dismissed from the Conversation tab's Done list; a newer comment brings it back. */
  dismissed?: boolean;
  comments: ExoComment[];
  /** The context the thread belongs to, such as a repo; set when the thread starts and never changed. */
  contextId?: string | null;
}

/** How a context is doing, from most to least urgent; each tool maps its own states onto these. */
export type ContextLevel = "needs-you" | "waiting" | "in-progress" | "done";

export const contextLevels: readonly ContextLevel[] = ["needs-you", "waiting", "in-progress", "done"];

export const contextLevelLabel: Record<ContextLevel, string> = {
  "needs-you": "Needs you",
  waiting: "Waiting",
  "in-progress": "In progress",
  done: "Done",
};

/** One thing a session works on, such as a repo or a case, as every tool reports it to the Session tab. */
export interface ExoContext {
  id: string;
  /** What the tool calls a context, such as `repo` or `case`. */
  kind: string;
  label: string;
  /** The local folder or the address the context lives at, shown so the engineer knows where the agent acts. */
  location: string;
  level: ContextLevel;
  /** Where the context is now, in plain words. */
  statusLine: string;
}
