import { useEffect, useState } from "react";
import { api } from "../api/client";

/** Shorter text matches too much of a repo to be worth a search. */
export const minSearchLength = 2;

/** How long typing must pause before the search runs. */
const searchDelayMs = 300;

export type ContentSearch =
  | { state: "off" }
  | { state: "searching" }
  | { state: "error"; message: string }
  | { state: "done"; lines: ReadonlyMap<string, number>; truncated: boolean };

/**
 * The files whose content holds `text`, searched again when the text or the review's version changes. Off while
 * `enabled` is false or the text is too short.
 */
export function useContentSearch(reviewId: string, text: string, enabled: boolean, version: string): ContentSearch {
  const trimmed = text.trim();
  const active = enabled && trimmed.length >= minSearchLength;
  const [result, setResult] = useState<{ key: string; search: ContentSearch } | null>(null);
  const key = `${trimmed}\n${version}`;

  useEffect(() => {
    if (!active) return;
    let cancelled = false;
    const timer = window.setTimeout(() => {
      api.search(reviewId, trimmed).then(
        (found) =>
          !cancelled &&
          setResult({ key, search: { state: "done", lines: new Map(found.files.map((f) => [f.path, f.lines])), truncated: found.truncated } }),
        (error: unknown) =>
          !cancelled && setResult({ key, search: { state: "error", message: error instanceof Error ? error.message : String(error) } }),
      );
    }, searchDelayMs);
    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [reviewId, trimmed, active, key]);

  if (!active) return { state: "off" };
  return result?.key === key ? result.search : { state: "searching" };
}
