import { useSyncExternalStore } from "react";
import { loadWrapLines, saveWrapLines } from "./prefs";

let wrap: boolean | null = null;
const listeners = new Set<() => void>();

const read = () => (wrap ??= loadWrapLines());

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => void listeners.delete(listener);
}

function set(next: boolean) {
  wrap = next;
  saveWrapLines(next);
  for (const listener of listeners) listener();
}

/** Whether long lines wrap, and the way to change it: one remembered choice for every file on the page. */
export function useWrapLines(): [boolean, (wrap: boolean) => void] {
  return [useSyncExternalStore(subscribe, read), set];
}
