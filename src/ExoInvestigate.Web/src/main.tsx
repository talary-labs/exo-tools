import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { applyTheme, loadTheme } from "@exo/ui";
import "@exo/ui/styles.css";
import "./styles.css";
import { App } from "./App";

// Before the first render, so the page never shows in the wrong theme.
applyTheme(loadTheme());

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
