import { PaintbrushIcon } from "../icons/icons";
import { themes, type ThemeChoice } from "./prefs";

/** The header's theme list: System, then every named theme. */
export function ThemePicker({ theme, onChange }: { theme: ThemeChoice; onChange: (theme: ThemeChoice) => void }) {
  return (
    <span className="theme-picker">
      <PaintbrushIcon />
      <select className="theme-select" aria-label="Theme" title="Theme" value={theme} onChange={(e) => onChange(e.target.value as ThemeChoice)}>
        <option value="system">System</option>
        {themes.map((t) => (
          <option key={t.id} value={t.id}>
            {t.label}
          </option>
        ))}
      </select>
    </span>
  );
}
