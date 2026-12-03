import type { AuthorKind, Side, Thread } from "../api/types";
import { foldsByDefault, isAzureDevOps } from "../azureDevOps/azureDevOps";

export interface LineRange {
  side: Side;
  startLine: number;
  endLine: number;
}

export interface FileThreads {
  /** Threads shown under a line, keyed by `lineKey`, oldest first. */
  placed: Map<string, Thread[]>;
  /** Threads of the file that have no line in the current view, such as outdated ones. */
  listed: Thread[];
}

/** Lines in a file's text; a final newline does not start another line. */
export const lineCount = (text: string) =>
  text === "" ? 0 : (text.endsWith("\n") ? text.slice(0, -1) : text).split("\n").length;

export const lineKey =(side: Side, line: number) => `${side}:${line}`;

const byCreation = (a: Thread, b: Thread) => {
  const at = a.comments[0]?.createdAt ?? "";
  const bt = b.comments[0]?.createdAt ?? "";
  return at < bt ? -1 : at > bt ? 1 : 0;
};

/**
 * Places the threads of one file under the last line they refer to. `lineCounts` gives each side's
 * line count in the current view; a side that is missing, or a line past its end, lists the thread instead.
 */
export function placeThreads(threads: Thread[], path: string, lineCounts: Partial<Record<Side, number>>): FileThreads {
  const placed = new Map<string, Thread[]>();
  const listed: Thread[] = [];
  for (const thread of threads.filter((t) => t.file === path).sort(byCreation)) {
    const range = threadRange(thread);
    const count = range ? lineCounts[range.side] : undefined;
    if (range === null || count === undefined || range.endLine > count) {
      listed.push(thread);
      continue;
    }
    const key = lineKey(range.side, range.endLine);
    placed.set(key, [...(placed.get(key) ?? []), thread]);
  }
  return { placed, listed };
}

/** The lines a thread sits on now, or null when it is outdated or has no lines. */
export function threadRange(thread: Thread): LineRange | null {
  if (thread.outdated || thread.side === null || thread.startLine === null || thread.endLine === null) return null;
  return { side: thread.side, startLine: thread.startLine, endLine: thread.endLine };
}

export const isDraftOnly = (thread: Thread) => thread.comments.every((c) => c.state === "draft");

/** Azure DevOps threads can be resolved locally at any time; ExoCode threads once a comment was sent. */
export const canResolve = (thread: Thread) => isAzureDevOps(thread) || thread.comments.some((c) => c.state === "sent");

export const draftCount = (threads: Thread[]) =>
  threads.reduce((sum, t) => sum + t.comments.filter((c) => c.state === "draft").length, 0);

export interface FileCommentCount {
  /** Open ExoCode threads. */
  openThreads: number;
  /** Open pull request threads. */
  prThreads: number;
  /** Open ExoCode threads the agent replied in, plus the explanation steps on the file. */
  agentItems: number;
  hasDrafts: boolean;
  /** An open comment editor on the file holds text not saved as a draft. */
  hasUnsaved: boolean;
}

const emptyCount = (): FileCommentCount => ({ openThreads: 0, prThreads: 0, agentItems: 0, hasDrafts: false, hasUnsaved: false });

/** Open threads (not folded by default), explanation steps, drafts and unsaved text per file path; threads without a file are left out. */
export function commentCountsByFile(
  threads: Thread[],
  steps: readonly { file: string }[] = [],
  unsaved: ReadonlySet<string> = new Set(),
): Map<string, FileCommentCount> {
  const counts = new Map<string, FileCommentCount>();
  for (const file of unsaved) counts.set(file, { ...emptyCount(), hasUnsaved: true });
  for (const step of steps) {
    const count = counts.get(step.file) ?? emptyCount();
    count.agentItems++;
    counts.set(step.file, count);
  }
  for (const thread of threads) {
    if (thread.file === null) continue;
    const count = counts.get(thread.file) ?? emptyCount();
    if (!foldsByDefault(thread)) {
      if (isAzureDevOps(thread)) count.prThreads++;
      else count.openThreads++;
      if (!isAzureDevOps(thread) && thread.comments.some((c) => c.author.kind === "agent")) count.agentItems++;
    }
    if (thread.comments.some((c) => c.state === "draft")) count.hasDrafts = true;
    counts.set(thread.file, count);
  }
  return counts;
}

/** True when the file has a marker in the tree: an open thread, an explanation step, a draft or unsaved text. */
export const hasActiveComments = (count: FileCommentCount | undefined) =>
  count !== undefined && (count.openThreads > 0 || count.prThreads > 0 || count.agentItems > 0 || count.hasDrafts || count.hasUnsaved);

/** The first `length` characters of the thread's first comment on one line, for a folded thread. */
export function threadPreview(thread: Thread, length = 80): string {
  const text = (thread.comments[0]?.body ?? "").replace(/\s+/g, " ").trim();
  return text.length <= length ? text : `${text.slice(0, length - 1)}…`;
}

export const authorLabel: Record<AuthorKind, string> = {
  developer: "You",
  agent: "Agent",
  "azure-devops": "Azure DevOps",
};

/** "line 42" or "lines 40-45" for a range. */
export function describeLines(startLine: number, endLine: number): string {
  return startLine === endLine ? `line ${startLine}` : `lines ${startLine}-${endLine}`;
}

/** The lines of every placed thread that is not folded, to highlight in the view. */
export function highlightRanges(placed: Map<string, Thread[]>): LineRange[] {
  return [...placed.values()]
    .flat()
    .filter((t) => !foldsByDefault(t))
    .map(threadRange)
    .filter((r): r is LineRange => r !== null);
}
