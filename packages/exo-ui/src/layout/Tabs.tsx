import type { ReactNode } from "react";

export interface TabItem<TId extends string = string> {
  id: TId;
  label: string;
  /** What the tab shows, as its tooltip. */
  hint: string;
  icon: ReactNode;
  /** Shown in a bubble after the label; left out when undefined. */
  count?: number;
  /** Says what the count counts, on hover. */
  countTitle?: string;
}

/** The page's tabs, as on a GitHub pull request; each has an icon and an optional count. */
export function Tabs<TId extends string>({
  tabs,
  current,
  onChange,
  label = "Sections",
  end,
}: {
  tabs: TabItem<TId>[];
  current: TId;
  onChange: (tab: TId) => void;
  label?: string;
  /** Controls at the right end of the tab bar, such as a tool's Finish button. */
  end?: ReactNode;
}) {
  return (
    <nav className="tabs" aria-label={label}>
      {tabs.map((tab) => (
        <button
          key={tab.id}
          type="button"
          aria-current={tab.id === current ? "page" : undefined}
          className={`tab${tab.id === current ? " selected" : ""}`}
          title={tab.hint}
          onClick={() => onChange(tab.id)}
        >
          {tab.icon}
          {tab.label}
          {tab.count !== undefined && (
            <span className="tab-count" title={tab.countTitle}>
              {tab.count}
            </span>
          )}
        </button>
      ))}
      {end !== undefined && (
        <>
          <span className="spacer" />
          <span className="tabs-end">{end}</span>
        </>
      )}
    </nav>
  );
}
