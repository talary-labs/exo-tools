import type { SwitcherEntry } from "@exo/ui";
import type { RepoContext, WatchSummary } from "../api/types";

/** The drop-down's id of a watched change, or of a repo with nothing watched. */
export const entryId = (repoId: string, watchId: string | null) => (watchId ? `${repoId}/${watchId}` : repoId);

export function parseEntryId(id: string): { repo: string; watch: string | null } {
  const [repo, watch] = id.split("/");
  return { repo: repo!, watch: watch ?? null };
}

/** For example "PR 114473 · Point the SLO alerts at ADX", or the short commit when no pull request is known. */
export function changeLabel(watch: WatchSummary): string {
  const name = watch.pullRequestId !== null ? `PR ${watch.pullRequestId}` : watch.commit.slice(0, 7);
  return name === watch.title ? name : `${name} · ${watch.title}`;
}

/** The entry of the place shown, else the first entry of its repo, so the drop-down always names the repo shown. */
export function currentEntry(entries: readonly SwitcherEntry[], repoId: string | null, watchId: string | null): string | null {
  if (repoId === null) return null;
  const id = entryId(repoId, watchId);
  return entries.some((e) => e.id === id) ? id : (entries.find((e) => parseEntryId(e.id).repo === repoId)?.id ?? null);
}

/** Every watched change of the session under its repo; a repo with nothing watched is one entry of its own. */
export function switcherEntries(contexts: readonly RepoContext[]): SwitcherEntry[] {
  return contexts.flatMap((repo) =>
    repo.watches.length === 0
      ? [{ id: entryId(repo.id, null), kind: "Repo", label: repo.label, level: repo.level, group: repo.label }]
      : repo.watches.map((watch) => ({ id: entryId(repo.id, watch.id), kind: "Change", label: changeLabel(watch), level: watch.level, group: repo.label })),
  );
}
