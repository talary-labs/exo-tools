import { useCallback, useEffect, useLayoutEffect, useState } from "react";
import { loadTheme, saveTheme, themes, type ColorScheme, type ThemeChoice, type ThemeId } from "./prefs";


const query = "(prefers-color-scheme: dark)";

const schemeOf = Object.fromEntries(themes.map((t) => [t.id, t.scheme])) as Record<ThemeId, ColorScheme>;

const systemIsDark = () => window.matchMedia?.(query).matches ?? false;

/** The theme the page shows: the chosen one, or under System the light or dark theme the operating system asks for. */
export const resolveTheme = (choice: ThemeChoice, systemDark: boolean): ThemeId =>
  choice === "system" ? (systemDark ? "vscode-dark" : "github-light") : choice;

export const effectiveScheme = (choice: ThemeChoice, systemDark: boolean): ColorScheme =>
  schemeOf[resolveTheme(choice, systemDark)];

/** Marks the root element with the theme the CSS shows. */
export function applyTheme(choice: ThemeChoice, systemDark = systemIsDark(), root: HTMLElement = document.documentElement): void {
  root.dataset.theme = resolveTheme(choice, systemDark);
}

export interface Theme {
  choice: ThemeChoice;
  scheme: ColorScheme;
  setChoice: (choice: ThemeChoice) => void;
}

export function useTheme(): Theme {
  const [choice, setChoiceState] = useState<ThemeChoice>(() => loadTheme());
  const [systemDark, setSystemDark] = useState(systemIsDark);

  useEffect(() => {
    const media = window.matchMedia(query);
    const onChange = () => setSystemDark(media.matches);
    media.addEventListener("change", onChange);
    return () => media.removeEventListener("change", onChange);
  }, []);

  // Another tool may have changed the shared choice while this page was in the background.
  useEffect(() => {
    const reload = () => {
      if (document.visibilityState === "visible") setChoiceState(loadTheme());
    };
    window.addEventListener("focus", reload);
    document.addEventListener("visibilitychange", reload);
    return () => {
      window.removeEventListener("focus", reload);
      document.removeEventListener("visibilitychange", reload);
    };
  }, []);

  useLayoutEffect(() => applyTheme(choice, systemDark), [choice, systemDark]);

  const setChoice = useCallback((next: ThemeChoice) => {
    setChoiceState(next);
    saveTheme(next);
  }, []);

  return { choice, scheme: effectiveScheme(choice, systemDark), setChoice };
}
