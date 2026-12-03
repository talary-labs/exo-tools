import { useCallback, useState } from "react";
import { defaultSidebarWidth, loadSidebarHidden, loadSidebarWidth, saveSidebarHidden, saveSidebarWidth } from "../lib/prefs";
import { clampSidebarWidth } from "./Splitter";

/** The file list's width and whether it is hidden, remembered across visits. */
export function useSidebarLayout() {
  const [width, setWidth] = useState(() => clampSidebarWidth(loadSidebarWidth()));
  const [hidden, setHidden] = useState(() => loadSidebarHidden());

  const toggle = useCallback((next: boolean) => {
    setHidden(next);
    saveSidebarHidden(next);
  }, []);

  const reset = useCallback(() => {
    setWidth(defaultSidebarWidth);
    saveSidebarWidth(defaultSidebarWidth);
  }, []);

  return { width, hidden, resize: setWidth, save: saveSidebarWidth, toggle, reset };
}
