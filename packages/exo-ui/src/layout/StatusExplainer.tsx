import { useEffect, useRef, useState, type ReactNode } from "react";

export interface StatusMeaning {
  /** The status as the page shows it. */
  label: string;
  meaning: string;
  current: boolean;
}

interface StatusExplainerProps {
  /** Names the panel, such as "Agent status". */
  title: string;
  className: string;
  meanings: StatusMeaning[];
  /** What the status shows now. */
  children: ReactNode;
}

/** A status that opens, on click, a panel saying what each of its values means. */
export function StatusExplainer({ title, className, meanings, children }: StatusExplainerProps) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLSpanElement>(null);
  const button = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) return;
    const closeOutside = (event: MouseEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    // Marked as handled so the page's own Escape shortcut does not also run.
    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key !== "Escape") return;
      event.preventDefault();
      setOpen(false);
      button.current?.focus();
    };
    document.addEventListener("mousedown", closeOutside);
    document.addEventListener("keydown", closeOnEscape);
    return () => {
      document.removeEventListener("mousedown", closeOutside);
      document.removeEventListener("keydown", closeOnEscape);
    };
  }, [open]);

  return (
    <span className="status-explainer" ref={root}>
      <button
        ref={button}
        type="button"
        className={`status-button ${className}`}
        aria-expanded={open}
        title={`${title}: click to see what each value means`}
        onClick={() => setOpen((shown) => !shown)}
      >
        {children}
      </button>
      {open && (
        <div className="status-panel" role="dialog" aria-label={title}>
          <h3>{title}</h3>
          <dl>
            {meanings.map((m) => (
              <div key={m.label} className={m.current ? "current" : undefined} aria-current={m.current ? "true" : undefined}>
                <dt>{m.label}</dt>
                <dd>{m.meaning}</dd>
              </div>
            ))}
          </dl>
        </div>
      )}
    </span>
  );
}
