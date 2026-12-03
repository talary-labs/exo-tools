import { useEffect, useId, useRef, type KeyboardEvent, type ReactNode, type RefObject } from "react";

const focusable = "button:not([tabindex='-1']), [href], input, select, textarea, [tabindex]:not([tabindex='-1'])";

interface DialogProps {
  title: string;
  onClose: () => void;
  /** Keys besides Escape that close the dialog. */
  closeKeys?: string[];
  className?: string;
  /** Takes the focus when the dialog opens; the first focusable element when not set. */
  initialFocus?: RefObject<HTMLElement | null>;
  children: ReactNode;
}

/** A modal dialog; focus stays inside until it closes, then returns where it was. */
export function Dialog({ title, onClose, closeKeys = [], className = "", initialFocus, children }: DialogProps) {
  const dialog = useRef<HTMLDivElement>(null);
  const titleId = useId();

  useEffect(() => {
    const previous = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    (initialFocus?.current ?? dialog.current?.querySelector<HTMLElement>(focusable))?.focus();
    return () => previous?.focus();
  }, []);

  const onKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === "Escape" || closeKeys.includes(event.key)) {
      event.preventDefault();
      event.stopPropagation();
      onClose();
      return;
    }
    if (event.key !== "Tab") {
      event.stopPropagation();
      return;
    }
    const items = [...(dialog.current?.querySelectorAll<HTMLElement>(focusable) ?? [])];
    if (items.length === 0) return;
    const first = items[0]!;
    const last = items[items.length - 1]!;
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  };

  return (
    <div className="overlay" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div
        ref={dialog}
        className={`help-dialog ${className}`.trim()}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        onKeyDown={onKeyDown}
      >
        <div className="help-header">
          <h2 id={titleId}>{title}</h2>
          <button type="button" className="link-button" title="Close this dialog (Esc)" onClick={onClose}>
            Close
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}
