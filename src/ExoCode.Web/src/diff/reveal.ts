import { changeDefaultComposeLength, getCurrentComposeLength, SplitSide, type DiffFile } from "@git-diff-view/file";
import type { Side } from "../api/types";
import type { LinePoint } from "../comments/lineSelection";

export type DiffMode = "split" | "unified";

interface ModeAccess {
  indexOf: (line: number, side: SplitSide) => number;
  isHidden: (index: number) => boolean;
  gap: (key: number) => { start: number; end: number; last: boolean } | null;
  expand: (direction: "up" | "down" | "all", key: number) => void;
  length: number;
}

const toSplitSide = (side: Side) => (side === "base" ? SplitSide.old : SplitSide.new);

function access(file: DiffFile, mode: DiffMode): ModeAccess {
  if (mode === "split") {
    return {
      indexOf: file.getSplitLineIndexByLineNumber,
      isHidden: (i) => !!(file.getSplitLeftLine(i)?.isHidden || file.getSplitRightLine(i)?.isHidden),
      gap: (key) => {
        const hunk = file.getSplitHunkLine(key);
        const info = hunk?.splitInfo;
        return hunk && info ? { start: info.startHiddenIndex, end: info.endHiddenIndex, last: !!hunk.isLast } : null;
      },
      expand: (direction, key) => file.onSplitHunkExpand(direction, key, false),
      length: file.splitLineLength,
    };
  }
  return {
    indexOf: file.getUnifiedLineIndexByLineNumber,
    isHidden: (i) => !!file.getUnifiedLine(i)?.isHidden,
    gap: (key) => {
      const hunk = file.getUnifiedHunkLine(key);
      const info = hunk?.unifiedInfo;
      return hunk && info ? { start: info.startHiddenIndex, end: info.endHiddenIndex, last: !!hunk.isLast } : null;
    },
    expand: (direction, key) => file.onUnifiedHunkExpand(direction, key, false),
    length: file.unifiedLineLength,
  };
}

/** The key of the folded gap holding `index`; a gap's key is at or after its end. */
function gapKeyOf(view: ModeAccess, index: number): number | null {
  for (let key = index + 1; key <= view.length; key++) {
    const gap = view.gap(key);
    if (gap && gap.start <= index && index < gap.end) return key;
  }
  return null;
}

/**
 * Unfolds the given lines plus `context` lines around each, from the nearer edge of their folded gap, so a
 * long file opens only what its threads need. Returns whether anything was unfolded; the caller re-renders.
 * `notify` tells the file's subscribers; leave it off while rendering.
 */
export function revealLines(file: DiffFile, mode: DiffMode, lines: LinePoint[], notify = true, context = 3): boolean {
  if (!file.getExpandEnabled()) return false;
  const view = access(file, mode);
  const step = getCurrentComposeLength();
  let changed = false;
  try {
    for (const { side, line } of lines) {
      const index = view.indexOf(line, toSplitSide(side));
      if (index < 0 || !view.isHidden(index)) continue;
      const key = gapKeyOf(view, index);
      const gap = key === null ? null : view.gap(key);
      if (key === null || gap === null) continue;

      const fromTop = index + context + 1 - gap.start;
      const fromBottom = gap.end - (index - context);
      if (Math.min(fromTop, fromBottom) >= gap.end - gap.start) {
        view.expand("all", key);
      } else if (fromTop <= fromBottom || gap.last) {
        changeDefaultComposeLength(fromTop);
        view.expand("down", key);
      } else {
        changeDefaultComposeLength(fromBottom);
        view.expand("up", key);
      }
      changed = true;
    }
  } finally {
    changeDefaultComposeLength(step);
  }
  if (changed && notify) file.notifyAll();
  return changed;
}
