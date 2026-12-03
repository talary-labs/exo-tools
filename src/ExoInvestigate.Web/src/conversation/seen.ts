import type { ExoThread } from "@exo/ui";

const key = "exoinvestigate.seen";

/** When the engineer last looked at each thread, kept while the tab is open. */
export function loadSeen(): Record<string, string> {
  try {
    return JSON.parse(window.sessionStorage.getItem(key) ?? "{}") as Record<string, string>;
  } catch {
    return {};
  }
}

/** Marks the threads as looked at now. */
export function markSeen(threads: readonly ExoThread[], now = new Date().toISOString()): Record<string, string> {
  const seen = { ...loadSeen(), ...Object.fromEntries(threads.map((t) => [t.id, now])) };
  try {
    window.sessionStorage.setItem(key, JSON.stringify(seen));
  } catch {
    // Without storage the dot only comes back after a reload.
  }
  return seen;
}

/** The time the engineer last looked at every one of the threads, or null when one was never looked at. */
export function seenAtOf(threads: readonly ExoThread[], seen: Record<string, string>): string | null {
  const times = threads.map((t) => seen[t.id]);
  return times.some((t) => t === undefined) ? null : (times as string[]).sort()[0]!;
}
