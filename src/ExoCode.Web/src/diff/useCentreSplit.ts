import { useRef, useState, type CSSProperties, type MouseEvent, type PointerEvent } from "react";
import { clampSplitPercent, defaultSplitPercent, loadSplitPercent, saveSplitPercent } from "../lib/prefs";

/** The line the diff library draws between the two sides of the side by side diff. */
const splitLine = ".split-diff-view-normal > .diff-split-line";

export const splitPercentVar = "--split-base";

/**
 * Lets the developer drag the line between the sides of the side by side diff, or double-click it to centre it.
 * The handlers go on an element around the diff; the width is remembered for every diff.
 */
export function useCentreSplit() {
  const [percent, setPercent] = useState(loadSplitPercent);
  const drag = useRef<{ view: HTMLElement; holder: HTMLElement; percent: number } | null>(null);

  const onPointerDown = (event: PointerEvent<HTMLElement>) => {
    const line = (event.target as Element).closest(splitLine);
    if (event.button !== 0 || line === null) return;
    event.preventDefault();
    (line as HTMLElement).setPointerCapture?.(event.pointerId);
    drag.current = { view: line.parentElement as HTMLElement, holder: event.currentTarget, percent };
  };

  const onPointerMove = (event: PointerEvent<HTMLElement>) => {
    const current = drag.current;
    if (current === null) return;
    const box = current.view.getBoundingClientRect();
    if (box.width <= 0) return;
    current.percent = clampSplitPercent(((event.clientX - box.left) / box.width) * 100);
    // Set on the element while dragging, so the diff does not render again on every move.
    current.holder.style.setProperty(splitPercentVar, `${current.percent}%`);
  };

  const onPointerUp = () => {
    const current = drag.current;
    drag.current = null;
    if (current === null || current.percent === percent) return;
    setPercent(current.percent);
    saveSplitPercent(current.percent);
  };

  const onDoubleClick = (event: MouseEvent<HTMLElement>) => {
    if ((event.target as Element).closest(splitLine) === null) return;
    event.currentTarget.style.setProperty(splitPercentVar, `${defaultSplitPercent}%`);
    setPercent(defaultSplitPercent);
    saveSplitPercent(defaultSplitPercent);
  };

  const style = { [splitPercentVar]: `${percent}%` } as CSSProperties;
  return { style, onPointerDown, onPointerMove, onPointerUp, onPointerCancel: onPointerUp, onDoubleClick };
}
