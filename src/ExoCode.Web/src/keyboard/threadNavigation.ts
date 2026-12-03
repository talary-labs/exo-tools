import type { Thread } from "../api/types";
import { foldsByDefault, isPullRequestTabThread } from "../azureDevOps/azureDevOps";

const lineOf = (thread: Thread) => (thread.outdated ? thread.anchor?.startLine : thread.startLine) ?? 0;

/**
 * The threads `n` and `p` move through: unresolved file threads in tree order, outdated ones first in each
 * file (they are listed above its diff), then by line. Resolved, folded and Pull Request tab threads are left out.
 */
export function threadOrder(threads: Thread[], fileOrder: string[]): Thread[] {
  const rank = new Map(fileOrder.map((path, i) => [path, i]));
  return threads
    .filter((t) => t.file !== null && rank.has(t.file) && !isPullRequestTabThread(t) && !foldsByDefault(t))
    .sort((a, b) => {
      const byFile = rank.get(a.file!)! - rank.get(b.file!)!;
      if (byFile !== 0) return byFile;
      if (a.outdated !== b.outdated) return a.outdated ? -1 : 1;
      return lineOf(a) - lineOf(b);
    });
}

/** Where the developer is in the thread order: on a thread, or before the thread at index `gap`. */
export type ThreadCursor = { at: number } | { gap: number };

/** The index `n` (`direction` 1) or `p` (-1) moves to, or null when there is nothing in that direction. */
export function stepThread(order: Thread[], cursor: ThreadCursor, direction: 1 | -1): number | null {
  const index = "at" in cursor ? cursor.at + direction : direction === 1 ? cursor.gap : cursor.gap - 1;
  return index >= 0 && index < order.length ? index : null;
}

/**
 * The cursor of a developer who scrolled: before the first thread of the open file at or below the top of
 * the view, or past the open file's threads when none is. `firstBelowTop` is that thread's id.
 */
export function cursorFromView(order: Thread[], fileOrder: string[], openPath: string | null, firstBelowTop: string | null): ThreadCursor {
  if (firstBelowTop !== null) {
    const index = order.findIndex((t) => t.id === firstBelowTop);
    if (index >= 0) return { gap: index };
  }
  const openRank = openPath === null ? -1 : fileOrder.indexOf(openPath);
  if (openRank < 0) return { gap: 0 };
  const after = order.findIndex((t) => fileOrder.indexOf(t.file!) > openRank);
  return { gap: after < 0 ? order.length : after };
}
