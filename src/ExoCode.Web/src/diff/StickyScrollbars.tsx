import { useEffect, useRef, useState, type RefObject } from "react";

/** The diff library's scrolling sides: base then branch side by side, or the one table inline. */
const sideSelectors = [".old-diff-table-wrapper", ".new-diff-table-wrapper", ".unified-diff-table-wrapper"];

interface StickyScrollbarsProps {
  diff: RefObject<HTMLElement | null>;
}

/**
 * A horizontal scroll bar for each side of the diff that stays at the bottom of the view, as the sides' own bars sit
 * under the last line. Scrolling one side scrolls the other by the same amount.
 */
export function StickyScrollbars({ diff }: StickyScrollbarsProps) {
  const [sides, setSides] = useState<HTMLElement[]>([]);
  const bars = useRef<(HTMLDivElement | null)[]>([]);
  const [widths, setWidths] = useState<number[]>([]);

  // The library draws its tables after it mounts, and draws them again for another layout.
  useEffect(() => {
    const root = diff.current;
    if (root === null) return;
    const find = () => {
      const found = sideSelectors.flatMap((selector) => [...root.querySelectorAll<HTMLElement>(selector)]);
      setSides((current) => (current.length === found.length && current.every((side, i) => side === found[i]) ? current : found));
    };
    find();
    const changes = new MutationObserver(find);
    changes.observe(root, { childList: true, subtree: true });
    return () => changes.disconnect();
  }, [diff]);

  useEffect(() => {
    const measure = () => setWidths(sides.map((side) => (side.scrollWidth > side.clientWidth ? side.scrollWidth : 0)));
    const followers = sides.map((side, index) => () => {
      const bar = bars.current[index];
      if (bar && bar.scrollLeft !== side.scrollLeft) bar.scrollLeft = side.scrollLeft;
    });
    sides.forEach((side, index) => side.addEventListener("scroll", followers[index]!));
    const resizes = typeof ResizeObserver === "undefined" ? null : new ResizeObserver(measure);
    for (const side of sides) {
      resizes?.observe(side);
      if (side.firstElementChild) resizes?.observe(side.firstElementChild);
    }
    measure();
    return () => {
      resizes?.disconnect();
      sides.forEach((side, index) => side.removeEventListener("scroll", followers[index]!));
    };
  }, [sides]);

  if (!widths.some((width) => width > 0)) return null;
  const scrollTo = (left: number) => {
    for (const side of sides) if (side.scrollLeft !== left) side.scrollLeft = left;
  };
  return (
    <div className="diff-scrollbars" aria-hidden>
      {widths.map((width, index) => (
        <div
          key={index}
          className="diff-scrollbar"
          ref={(bar) => {
            bars.current[index] = bar;
          }}
          onScroll={(event) => scrollTo(event.currentTarget.scrollLeft)}
        >
          <div style={{ width: width > 0 ? width : "100%" }} />
        </div>
      ))}
    </div>
  );
}
