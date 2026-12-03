import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "@git-diff-view/react/styles/diff-view-pure.css";
import "@exo/ui/styles.css";
import "./styles.css";
import { App } from "./App";
import { loadTheme } from "./lib/prefs";
import { applyTheme } from "./lib/useColorScheme";

// Before the first render, so the page never shows in the wrong theme.
applyTheme(loadTheme());

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
