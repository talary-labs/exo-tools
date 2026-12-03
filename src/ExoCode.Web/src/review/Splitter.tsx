import { useRef, type KeyboardEvent, type PointerEvent } from "react";

export const minSidebarWidth = 180;

const keyStep = 16;

/** The widest the file list may be, so the code keeps most of the window. */
export const maxSidebarWidth = () => Math.max(minSidebarWidth, Math.round(window.innerWidth * 0.7));

export const clampSidebarWidth = (width: number) => Math.min(maxSidebarWidth(), Math.max(minSidebarWidth, Math.round(width)));

interface SplitterProps {
  width: number;
  /** When the width changes. */
  onResize: (width: number) => void;
  /** When a change is final, to remember it. */
  onCommit: (width: number) => void;
  onReset: () => void;
}

/** The border between the file list and the code: drag it, use the arrow keys, or double-click to reset. */
export function Splitter({ width, onResize, onCommit, onReset }: SplitterProps) {
  const drag = useRef<{ startX: number; startWidth: number; width: number } | null>(null);

  const onPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) return;
    event.preventDefault();
    event.currentTarget.setPointerCapture?.(event.pointerId);
    drag.current = { startX: event.clientX, startWidth: width, width };
  };

  const onPointerMove = (event: PointerEvent<HTMLDivElement>) => {
    const current = drag.current;
    if (!current) return;
    current.width = clampSidebarWidth(current.startWidth + event.clientX - current.startX);
    onResize(current.width);
  };

  const onPointerUp = () => {
    const current = drag.current;
    drag.current = null;
    if (current && current.width !== current.startWidth) onCommit(current.width);
  };

  const onKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    const step = event.key === "ArrowLeft" ? -keyStep : event.key === "ArrowRight" ? keyStep : 0;
    if (step === 0) return;
    event.preventDefault();
    const next = clampSidebarWidth(width + step);
    onResize(next);
    onCommit(next);
  };

  return (
    <div
      className="splitter"
      role="separator"
      aria-orientation="vertical"
      aria-label="Resize the file list"
      aria-valuenow={width}
      aria-valuemin={minSidebarWidth}
      aria-valuemax={maxSidebarWidth()}
      tabIndex={0}
      title="Drag to resize the file list. Double-click to reset."
      onPointerDown={onPointerDown}
      onPointerMove={onPointerMove}
      onPointerUp={onPointerUp}
      onPointerCancel={onPointerUp}
      onKeyDown={onKeyDown}
      onDoubleClick={onReset}
    />
  );
}
