import { useEffect, useRef } from "react";

export type ShortcutAction = "nextFile" | "previousFile" | "nextThread" | "previousThread" | "toggleViewed" | "comment" | "help" | "escape";

const singleKeys: Record<string, ShortcutAction> = {
  j: "nextFile",
  k: "previousFile",
  n: "nextThread",
  p: "previousThread",
  v: "toggleViewed",
  c: "comment",
  "?": "help",
};

/** True when the key goes to a field the developer is typing in. */
export function isTypingTarget(target: EventTarget | null): boolean {
  if (!(target instanceof Element)) return false;
  const tag = target.tagName.toLowerCase();
  if (tag === "input" || tag === "textarea" || tag === "select") return true;
  return target.closest("[contenteditable]:not([contenteditable='false'])") !== null;
}

/** The action a window key press asks for, or null when it is not a shortcut or the developer is typing. */
export function shortcutFor(event: Pick<KeyboardEvent, "key" | "target" | "isComposing" | "ctrlKey" | "altKey" | "metaKey">): ShortcutAction | null {
  if (event.isComposing || isTypingTarget(event.target)) return null;
  if (event.key === "Escape") return "escape";
  if (event.ctrlKey || event.altKey || event.metaKey) return null;
  return singleKeys[event.key] ?? null;
}

export type ShortcutHandlers = Partial<Record<ShortcutAction, () => void>>;

/** Runs the handler of each shortcut pressed anywhere on the page. */
export function useShortcuts(handlers: ShortcutHandlers): void {
  const latest = useRef(handlers);
  latest.current = handlers;
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.defaultPrevented) return;
      const action = shortcutFor(event);
      const handler = action === null ? undefined : latest.current[action];
      if (!handler) return;
      if (action !== "escape") event.preventDefault();
      handler();
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);
}

/** True on macOS, where the save shortcut is Cmd+Enter. */
export { isMac, saveKeyLabel } from "@exo/ui";

export interface ShortcutHelp {
  keys: string[];
  action: string;
}

export const shortcutHelp = (mac: boolean): ShortcutHelp[] => [
  { keys: ["j", "k"], action: "Next / previous file" },
  { keys: ["n", "p"], action: "Next / previous unresolved thread" },
  { keys: ["v"], action: "Tick the open file as viewed, or untick it" },
  { keys: ["c"], action: "Comment on the selected lines" },
  { keys: [mac ? "Cmd+Enter" : "Ctrl+Enter"], action: "Save the comment" },
  { keys: ["Esc"], action: "Cancel the comment, close this help, or clear the selection or the pointed lines" },
  { keys: ["?"], action: "Show or hide this help" },
];
