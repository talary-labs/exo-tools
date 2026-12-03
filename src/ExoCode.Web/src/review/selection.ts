import type { Review } from "../api/types";
import { firstChangedFile } from "../tree/tree";

/**
 * The file to show after the review loads or refreshes: the open file while it is still changed, or
 * still browsable as an unchanged file; otherwise the first changed file.
 */
export function resolveSelection(
  current: string | null,
  previous: Review | null,
  next: Review,
  repoPaths: string[] | null,
): string | null {
  const fallback = () => firstChangedFile(next.files) ?? null;
  if (current === null) return fallback();
  if (next.files.some((f) => f.path === current)) return current;

  const wasChanged = previous?.files.some((f) => f.path === current) ?? false;
  if (!wasChanged && repoPaths?.includes(current)) return current;
  return fallback();
}
