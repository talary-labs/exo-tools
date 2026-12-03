import { randomBytes } from "node:crypto";
import type { CommentAuthor, Finish, NewThread, ReplyTo, Side, Thread, ThreadComment } from "../src/api/types";

export class MockError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    message = code,
  ) {
    super(message);
  }
}

interface Batch {
  id: string;
  kind: "feedback" | "finish";
  /** True on comments sent with Finish review. */
  finishes?: boolean;
  commentIds: string[];
  delivered: boolean;
}

export interface MockSource {
  head: () => string;
  mergeBase: string;
  /** File text on a side, or undefined when the file is not there or not in the review. */
  text: (path: string, side: Side) => string | undefined;
}

const you: CommentAuthor = { kind: "developer", name: "You" };
const agent: CommentAuthor = { kind: "agent", name: "Agent" };

const id = (prefix: string) => `${prefix}${randomBytes(5).toString("hex")}`;
const now = () => new Date().toISOString();
const lines = (text: string) => (text.endsWith("\n") ? text.slice(0, -1) : text).split("\n");

/** In-memory threads, drafts, batches and finish for the dev mock, following the HTTP contract. */
export class MockThreads {
  threads: Thread[] = [];
  batches: Batch[] = [];
  finished: Finish | null = null;
  closed = false;
  agentWaiting = false;
  lastDelivered: string | null = null;

  constructor(private readonly source: MockSource) {}

  private ensureOpen() {
    if (this.closed) throw new MockError(409, "review-closed");
  }

  private thread(threadId: string): Thread {
    const thread = this.threads.find((t) => t.id === threadId);
    if (!thread) throw new MockError(404, "not-found");
    return thread;
  }

  private comment(commentId: string): { thread: Thread; comment: ThreadComment } {
    for (const thread of this.threads) {
      const comment = thread.comments.find((c) => c.id === commentId);
      if (comment) return { thread, comment };
    }
    throw new MockError(404, "not-found");
  }

  private static checkBody(body: unknown): string {
    if (typeof body !== "string" || body.trim() === "" || body.length > 20000) {
      throw new MockError(400, "invalid-body", "The comment must have text and at most 20,000 characters.");
    }
    return body;
  }

  private newComment(author: CommentAuthor, body: string, state: ThreadComment["state"]): ThreadComment {
    const at = now();
    return { id: id("c_"), author, body, state, commit: this.source.head(), createdAt: at, updatedAt: at };
  }

  get draftCount(): number {
    return this.threads.reduce((sum, t) => sum + t.comments.filter((c) => c.state === "draft").length, 0);
  }

  create(input: Partial<NewThread>, replyTo: ReplyTo | null = null): Thread {
    this.ensureOpen();
    if (typeof input.file !== "string") throw new MockError(400, "invalid-file");
    if (input.side !== "base" && input.side !== "head") throw new MockError(400, "invalid-side");
    const text = this.source.text(input.file, input.side);
    if (text === undefined) {
      throw input.side === "base" && this.source.text(input.file, "head") !== undefined
        ? new MockError(400, "invalid-side", "The file does not exist at the merge base.")
        : new MockError(400, "invalid-file", "The file is not in the review.");
    }
    const all = lines(text);
    const { startLine, endLine } = input;
    if (!Number.isInteger(startLine) || !Number.isInteger(endLine) || startLine! < 1 || startLine! > endLine! || endLine! > all.length) {
      throw new MockError(400, "invalid-lines", "The lines are outside the file.");
    }
    const body = MockThreads.checkBody(input.body);
    const commit = input.side === "head" ? this.source.head() : this.source.mergeBase;
    const thread: Thread = {
      id: id("t_"),
      source: "exocode",
      file: input.file,
      side: input.side,
      startLine: startLine!,
      endLine: endLine!,
      anchor: { commit, file: input.file, startLine: startLine!, endLine: endLine!, code: all.slice(startLine! - 1, endLine!).join("\n") },
      outdated: false,
      resolved: false,
      comments: [{ ...this.newComment(you, body, "draft"), commit, replyTo }],
    };
    this.threads.push(thread);
    return thread;
  }

  /** Starts a thread from an explanation step: the agent's note, then the developer's draft. */
  createFromStep(input: Partial<NewThread>, note: string): Thread {
    const thread = this.create(input);
    thread.comments.unshift({ ...this.newComment(agent, note, "sent"), commit: thread.anchor!.commit });
    return thread;
  }

  reply(threadId: string, body: unknown): ThreadComment {
    this.ensureOpen();
    const thread = this.thread(threadId);
    const comment = this.newComment(you, MockThreads.checkBody(body), "draft");
    thread.comments.push(comment);
    return comment;
  }

  edit(commentId: string, body: unknown): ThreadComment {
    this.ensureOpen();
    const { comment } = this.comment(commentId);
    if (comment.state !== "draft") throw new MockError(409, "not-a-draft");
    comment.body = MockThreads.checkBody(body);
    comment.updatedAt = now();
    return comment;
  }

  remove(commentId: string): void {
    this.ensureOpen();
    const { thread, comment } = this.comment(commentId);
    if (comment.state !== "draft") throw new MockError(409, "not-a-draft");
    thread.comments = thread.comments.filter((c) => c !== comment);
    if (thread.comments.length === 0) this.threads = this.threads.filter((t) => t !== thread);
  }

  setResolved(threadId: string, resolved: unknown): void {
    this.ensureOpen();
    const thread = this.thread(threadId);
    const localOnly = thread.source === "azure-devops";
    if (!localOnly && !thread.comments.some((c) => c.state === "sent")) throw new MockError(409, "thread-has-only-drafts");
    thread.resolved = resolved === true;
  }

  send(): { batchId: string; commentCount: number } {
    this.ensureOpen();
    const drafts = this.threads.flatMap((t) => t.comments.filter((c) => c.state === "draft"));
    if (drafts.length === 0) throw new MockError(409, "no-drafts");
    const batch: Batch = { id: this.nextBatchId(), kind: "feedback", commentIds: drafts.map((c) => c.id), delivered: false };
    for (const c of drafts) c.state = "sent";
    this.batches.push(batch);
    this.finished = null;
    return { batchId: batch.id, commentCount: drafts.length };
  }

  finish(): { finishedAt: string; head: string; sentComments: number } {
    this.ensureOpen();
    const at = now();
    const drafts = this.threads.flatMap((t) => t.comments.filter((c) => c.state === "draft"));
    for (const c of drafts) c.state = "sent";
    this.batches.push(
      drafts.length > 0
        ? { id: this.nextBatchId(), kind: "feedback", finishes: true, commentIds: drafts.map((c) => c.id), delivered: false }
        : { id: this.nextBatchId(), kind: "finish", commentIds: [], delivered: false },
    );
    this.finished = { at, head: this.source.head() };
    return { finishedAt: at, head: this.finished.head, sentComments: drafts.length };
  }

  /** Undoes the finish and withdraws any finish the agent has not received. */
  reopen(): void {
    this.ensureOpen();
    this.finished = null;
    for (const b of this.batches.filter((b) => !b.delivered)) {
      if (b.kind === "finish") b.delivered = true;
      else b.finishes = false;
    }
  }

  /** Hands the oldest undelivered batch to a waiting agent, as `wait_for_feedback` would. */
  deliver(): Batch | null {
    const batch = this.batches.find((b) => !b.delivered) ?? null;
    if (batch) {
      batch.delivered = true;
      this.lastDelivered = batch.id;
      this.agentWaiting = false;
    }
    return batch;
  }

  /** Adds an agent reply to the given thread, or to the newest open thread whose last comment was sent by the developer. */
  agentReply(threadId: string | null, body: string, resolve: boolean): Thread | null {
    const thread = threadId
      ? this.thread(threadId)
      : [...this.threads]
          .reverse()
          .find((t) => !t.resolved && t.comments.at(-1)?.state === "sent" && t.comments.at(-1)?.author.kind === "developer");
    if (!thread) return null;
    thread.comments.push(this.newComment(agent, body, "sent"));
    if (resolve) thread.resolved = true;
    return thread;
  }

  private nextBatchId() {
    return `b_${String(this.batches.length + 1).padStart(4, "0")}`;
  }
}
