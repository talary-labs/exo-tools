import type { Side } from "../api/types";
import type { LineRange } from "./threads";

export interface LinePoint {
  side: Side;
  line: number;
}

/**
 * The range from `anchor` towards `target` on the anchor's side, stopping before the first line that is
 * not shown, so a selection never crosses a folded gap. A target on the other side selects the anchor alone.
 */
export function selectRange(anchor: LinePoint, target: LinePoint, isShown: (side: Side, line: number) => boolean): LineRange {
  if (target.side !== anchor.side) return { side: anchor.side, startLine: anchor.line, endLine: anchor.line };
  const step = target.line >= anchor.line ? 1 : -1;
  let reached = anchor.line;
  while (reached !== target.line && isShown(anchor.side, reached + step)) reached += step;
  return { side: anchor.side, startLine: Math.min(anchor.line, reached), endLine: Math.max(anchor.line, reached) };
}

/** A rendered row to highlight: its `data-line` value, and the side of its cells, or null for every cell. */
export interface HighlightRow {
  row: number;
  side: "old" | "new" | null;
}

/**
 * CSS that highlights the given rows inside the element with id `scopeId`. Plain attribute selectors keep
 * style recalculation cheap on long files with many threads.
 */
export function highlightCss(scopeId: string, rows: HighlightRow[], className = "line-highlight"): string {
  if (rows.length === 0) return "";
  // A split side is either cells of a shared row (wrapped) or a row of its own table (not wrapped).
  const selectors = rows.flatMap(({ row, side }) =>
    side === null
      ? [`#${scopeId} tr[data-line="${row}"] > td`]
      : [`#${scopeId} tr[data-line="${row}"] > td[data-side="${side}"]`, `#${scopeId} tr[data-line="${row}"][data-side="${side}"] > td`],
  );
  return `${selectors.join(",\n")} { box-shadow: inset 0 0 0 9999px var(--${className}); }`;
}

/** Every line of the ranges as rows, through `rowOf`, which returns null for a line that is not rendered. */
export function highlightRows(ranges: LineRange[], rowOf: (side: Side, line: number) => HighlightRow | null): HighlightRow[] {
  const rows: HighlightRow[] = [];
  for (const range of ranges) {
    for (let line = range.startLine; line <= range.endLine; line++) {
      const row = rowOf(range.side, line);
      if (row !== null) rows.push(row);
    }
  }
  return rows;
}

const diffSide = (side: Side) => (side === "base" ? "old" : "new");

/** The side and line of a line number cell that `target` sits in, or null outside one. */
export function linePointFromElement(target: Element | null): LinePoint | null {
  if (target === null || target.closest(".diff-add-widget-wrapper")) return null;

  const splitCell = target.closest("td.diff-line-old-num, td.diff-line-new-num");
  if (splitCell) {
    const line = Number(splitCell.querySelector("[data-line-num]")?.getAttribute("data-line-num"));
    if (!Number.isInteger(line) || line < 1) return null;
    return { side: splitCell.classList.contains("diff-line-old-num") ? "base" : "head", line };
  }

  const unifiedCell = target.closest("td.diff-line-num");
  if (!unifiedCell) return null;
  const read = (el: Element | null, attribute: string) => {
    const value = Number(el?.getAttribute(attribute));
    return Number.isInteger(value) && value > 0 ? value : null;
  };
  const hit = target.closest("[data-line-old-num], [data-line-new-num]");
  const hitOld = read(hit, "data-line-old-num");
  if (hitOld !== null) return { side: "base", line: hitOld };
  const hitNew = read(hit, "data-line-new-num");
  if (hitNew !== null) return { side: "head", line: hitNew };
  const newLine = read(unifiedCell.querySelector("[data-line-new-num]"), "data-line-new-num");
  if (newLine !== null) return { side: "head", line: newLine };
  const oldLine = read(unifiedCell.querySelector("[data-line-old-num]"), "data-line-old-num");
  return oldLine === null ? null : { side: "base", line: oldLine };
}

const positiveNumber = (el: Element | null | undefined, attribute: string) => {
  const value = Number(el?.getAttribute(attribute));
  return Number.isInteger(value) && value > 0 ? value : null;
};

/**
 * The line of the diff or code row holding `target`, on `side` when given, otherwise on the side of the
 * cell `target` sits in. Null outside a line row or when the row has no line on that side.
 */
export function linePointInRow(target: Element | null, side?: Side): LinePoint | null {
  const cell = target?.closest("td");
  const row = cell?.closest("tr");
  if (!cell || !row) return null;

  const unifiedNumbers = row.querySelector(":scope > td.diff-line-num");
  if (unifiedNumbers) {
    const newLine = positiveNumber(unifiedNumbers.querySelector("[data-line-new-num]"), "data-line-new-num");
    const oldLine = positiveNumber(unifiedNumbers.querySelector("[data-line-old-num]"), "data-line-old-num");
    const wanted = side ?? (newLine !== null ? "head" : "base");
    const line = wanted === "head" ? newLine : oldLine;
    return line === null ? null : { side: wanted, line };
  }

  const cellSide = cell.getAttribute("data-side") ?? row.getAttribute("data-side");
  if (cellSide !== "old" && cellSide !== "new" && side === undefined) return null;
  const wanted: Side = side ?? (cellSide === "old" ? "base" : "head");
  const numberCell = row.querySelector(`:scope > td.diff-line-${diffSide(wanted)}-num`);
  const line = positiveNumber(numberCell?.querySelector("[data-line-num]"), "data-line-num");
  return line === null ? null : { side: wanted, line };
}

const elementOf = (node: Node | null): Element | null =>
  node === null ? null : node.nodeType === Node.ELEMENT_NODE ? (node as Element) : node.parentElement;

/**
 * The lines a browser text selection covers inside `root`, on the side of its anchor. Null when the
 * selection is empty or does not start on a line row inside `root`.
 */
export function rangeFromTextSelection(selection: Selection | null, root: Element): LineRange | null {
  if (selection === null || selection.isCollapsed || selection.rangeCount === 0) return null;
  const anchorElement = elementOf(selection.anchorNode);
  if (anchorElement === null || !root.contains(anchorElement)) return null;
  const anchor = linePointInRow(anchorElement);
  if (anchor === null) return null;
  const focusElement = elementOf(selection.focusNode);
  const focus = focusElement !== null && root.contains(focusElement) ? linePointInRow(focusElement, anchor.side) : null;
  const other = focus?.line ?? anchor.line;
  return { side: anchor.side, startLine: Math.min(anchor.line, other), endLine: Math.max(anchor.line, other) };
}
