import { useEffect, useState, type ReactNode } from "react";
import { getJson } from "../api/http";
import type { ContextLevel } from "../conversation/types";
import { useBusy } from "../lib/useBusy";
import type { ThemeChoice } from "../theme/prefs";
import { ThemePicker } from "../theme/ThemePicker";

/** One piece of work of the session in the header's drop-down. */
export interface SwitcherEntry {
  id: string;
  /** What the work is, such as `Repo`; the entry reads "Repo: name". */
  kind: string;
  label: string;
  level: ContextLevel;
  /** Said after the name in brackets, such as the worktree folder. */
  hint?: string | null;
  /** Entries with the same group are listed together under it, such as the reviews of one repo. */
  group?: string | null;
}

interface ContextSwitcherProps {
  /** Names the drop-down for screen readers, such as "Repo". */
  label: string;
  entries: readonly SwitcherEntry[];
  current: string | null;
  onChange: (id: string) => void;
}

/** The drop-down of the session's work, with the level's dot of the one shown. */
export function ContextSwitcher({ label, entries, current, onChange }: ContextSwitcherProps) {
  if (entries.length === 0) return null;
  const shown = entries.find((e) => e.id === current);
  const option = (entry: SwitcherEntry) => (
    <option key={entry.id} value={entry.id}>
      {entryText(entry)}
    </option>
  );

  // Groups keep the order of their first entry; an entry with no group stands alone.
  const sections: { group: string | null; entries: SwitcherEntry[] }[] = [];
  for (const entry of entries) {
    const group = entry.group ?? null;
    const section = group === null ? undefined : sections.find((s) => s.group === group);
    if (section) section.entries.push(entry);
    else sections.push({ group, entries: [entry] });
  }

  return (
    <span className="context-switcher">
      <span className={`level-dot level-${shown?.level ?? "done"}`} aria-hidden />
      <select aria-label={label} title={`Pick which ${label.toLowerCase()} of this session to show`} value={current ?? ""} onChange={(e) => onChange(e.target.value)}>
        {sections.map((section) =>
          section.group === null ? (
            section.entries.map(option)
          ) : (
            <optgroup key={`group:${section.group}`} label={section.group}>
              {section.entries.map(option)}
            </optgroup>
          ),
        )}
      </select>
    </span>
  );
}

/** For example "Review: Shop.Api · feature/z (worktree: shop-z) · needs you". */
export function entryText(entry: SwitcherEntry): string {
  return `${entry.kind}: ${entry.label}${entry.hint ? ` (${entry.hint})` : ""}${entry.level === "needs-you" ? " · needs you" : ""}`;
}

interface ToolHeaderProps {
  /** The tool's mark. */
  icon: ReactNode;
  name: string;
  switcher?: ReactNode;
  summary?: ReactNode;
  /** Shown before the theme list, such as the environment an investigation reads. */
  facts?: ReactNode;
  theme: ThemeChoice;
  onThemeChange: (theme: ThemeChoice) => void;
  status: ReactNode;
  drafts: number;
  readOnly: boolean;
  onSend: () => Promise<void>;
  /** Says what Send to agent does, on hover. */
  sendHint?: string;
  /** The tool's own buttons, after Send to agent. */
  actions?: ReactNode;
  /** The tool's own rows under the shared one. */
  children?: ReactNode;
}

/** The running tool's version and the newest in the package source, as `/api/version` answers. */
export interface ToolVersion {
  current: string;
  newest: string | null;
  updateAvailable: boolean;
}

const versionCheckEvery = 30 * 60_000;

/** The tool's version, asked when the page opens and every 30 minutes; null until it answers or when it cannot. */
export function useToolVersion(): ToolVersion | null {
  const [version, setVersion] = useState<ToolVersion | null>(null);
  useEffect(() => {
    let current = true;
    const ask = () =>
      void Promise.resolve()
        .then(() => getJson<ToolVersion>("/api/version"))
        .then((answer) => current && setVersion(answer))
        .catch(() => undefined);
    ask();
    // The server checks in the background, so the first answer often has no newest version yet.
    const soon = window.setTimeout(ask, 20_000);
    const later = window.setInterval(ask, versionCheckEvery);
    return () => {
      current = false;
      window.clearTimeout(soon);
      window.clearInterval(later);
    };
  }, []);
  return version;
}

/** The header every tool shares: its mark, the session's work, the theme, the agent status and Send to agent. */
export function ToolHeader({
  icon,
  name,
  switcher,
  summary,
  facts,
  theme,
  onThemeChange,
  status,
  drafts,
  readOnly,
  onSend,
  sendHint = "Send your draft comments to the agent in one batch. It replies in the threads.",
  actions,
  children,
}: ToolHeaderProps) {
  const [sending, runSend] = useBusy();
  const version = useToolVersion();
  return (
    <header className="header">
      <div className="header-main">
        <span className="repo-name tool-name">
          {icon}
          {name}
        </span>
        {switcher}
        {summary && <span className="hint session-summary">{summary}</span>}
        <span className="spacer" />
        {version?.updateAvailable && (
          <span
            className="update-chip"
            title={`You run ${version.current}. Ask the agent to update Exo; it stops the running Exo tools, installs ${version.newest} and asks you to run /reload-plugins in each Claude session.`}
          >
            Update available: {version.newest}
          </span>
        )}
        {facts}
        <ThemePicker theme={theme} onChange={onThemeChange} />
        {status}
        <button
          type="button"
          className="primary"
          disabled={readOnly || sending || drafts === 0}
          title={drafts === 0 ? `${sendHint} Write a comment first.` : sendHint}
          onClick={() => void runSend(onSend)}
        >
          Send to agent ({drafts})
        </button>
        {actions}
      </div>
      {children}
    </header>
  );
}
