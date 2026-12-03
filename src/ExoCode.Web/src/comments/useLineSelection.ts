import { useEffect, useRef, useState, type PointerEvent } from "react";
import type { Side } from "../api/types";
import { linePointFromElement, selectRange, type LinePoint } from "./lineSelection";
import type { LineRange } from "./threads";

interface Drag {
  anchor: LinePoint;
  range: LineRange;
}

/**
 * Click, drag and shift-click selection on line numbers, read through event delegation on the
 * element that receives the returned handlers. `onSelect` gets the finished range.
 */
export function useLineSelection(
  enabled: boolean,
  isShown: (side: Side, line: number) => boolean,
  onSelect: (range: LineRange) => void,
) {
  const [drag, setDrag] = useState<Drag | null>(null);
  const anchor = useRef<LinePoint | null>(null);
  const latest = useRef({ drag, isShown, onSelect });
  latest.current = { drag, isShown, onSelect };

  const dragging = drag !== null;
  useEffect(() => {
    if (!dragging) return;
    const finish = () => {
      const current = latest.current.drag;
      setDrag(null);
      if (current) latest.current.onSelect(current.range);
    };
    window.addEventListener("pointerup", finish);
    return () => window.removeEventListener("pointerup", finish);
  }, [dragging]);

  const onPointerDown = (event: PointerEvent) => {
    if (!enabled || event.button !== 0) return;
    const point = linePointFromElement(event.target as Element);
    if (point === null) return;
    event.preventDefault();
    if (event.shiftKey && anchor.current?.side === point.side) {
      onSelect(selectRange(anchor.current, point, isShown));
      return;
    }
    anchor.current = point;
    setDrag({ anchor: point, range: { side: point.side, startLine: point.line, endLine: point.line } });
  };

  const onPointerOver = (event: PointerEvent) => {
    const current = latest.current.drag;
    if (current === null) return;
    const point = linePointFromElement(event.target as Element);
    if (point === null) return;
    const range = selectRange(current.anchor, point, isShown);
    if (range.startLine !== current.range.startLine || range.endLine !== current.range.endLine) {
      setDrag({ ...current, range });
    }
  };

  return { selecting: drag?.range ?? null, onPointerDown, onPointerOver };
}
