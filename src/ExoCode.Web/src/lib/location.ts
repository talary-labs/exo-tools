export function reviewIdFromPath(pathname: string): string | null {
  const match = /^\/reviews\/([^/]+)\/?$/.exec(pathname);
  return match ? decodeURIComponent(match[1]!) : null;
}

export function selectedFileFromSearch(search: string): string | null {
  const file = new URLSearchParams(search).get("file");
  return file ? file : null;
}

/** True when the address opens the All changes view. */
export const allChangesFromSearch = (search: string) => new URLSearchParams(search).get("view") === "all";

/** The same address with `?file=` set to the path, or removed for null; other parameters but `view` are kept. */
export function withSelectedFile(href: string, path: string | null): string {
  const url = new URL(href);
  url.searchParams.delete("view");
  if (path === null) url.searchParams.delete("file");
  else url.searchParams.set("file", path);
  return `${url.pathname}${url.search}${url.hash}`;
}

/** The same address opening the All changes view in place of a file. */
export function withAllChanges(href: string): string {
  const url = new URL(href);
  url.searchParams.delete("file");
  url.searchParams.set("view", "all");
  return `${url.pathname}${url.search}${url.hash}`;
}

/** The tab the address opens, when it names one the page keeps in the address. */
export const tabFromSearch = (search: string) => (new URLSearchParams(search).get("tab") === "commits" ? "commits" : null);

/** The commit the address opens on the Commits tab: a commit id, `uncommitted`, or null for the list. */
export const commitFromSearch = (search: string) => new URLSearchParams(search).get("commit") || null;

/** The same address on the Commits tab with `commit` chosen, or off the tab when `onTab` is false. */
export function withCommits(href: string, onTab: boolean, commit: string | null): string {
  const url = new URL(href);
  if (onTab) url.searchParams.set("tab", "commits");
  else url.searchParams.delete("tab");
  if (onTab && commit !== null) url.searchParams.set("commit", commit);
  else url.searchParams.delete("commit");
  return `${url.pathname}${url.search}${url.hash}`;
}
