import { readPrefs, writePrefs, documentCookies, type CookieJar } from "@exo/ui";

export { themes, prefsCookie, loadTheme, saveTheme, type ColorScheme, type ThemeChoice, type ThemeId, type CookieJar } from "@exo/ui";

export type DiffLayout = "split" | "unified";

const finite = (value: unknown) => (typeof value === "number" && Number.isFinite(value) ? value : undefined);

export function loadDiffLayout(jar: CookieJar = documentCookies): DiffLayout {
  const layout = readPrefs(jar).diffLayout;
  return layout === "split" || layout === "unified" ? layout : "split";
}

export function saveDiffLayout(layout: DiffLayout, jar: CookieJar = documentCookies): void {
  writePrefs({ diffLayout: layout }, jar);
}

/** Whether lines wider than the view wrap; off shows each line on one row. */
export function loadWrapLines(jar: CookieJar = documentCookies): boolean {
  return readPrefs(jar).wrapLines === true;
}

export function saveWrapLines(wrap: boolean, jar: CookieJar = documentCookies): void {
  writePrefs({ wrapLines: wrap }, jar);
}

export const defaultSidebarWidth = 320;

export function loadSidebarWidth(jar: CookieJar = documentCookies): number {
  return finite(readPrefs(jar).sidebarWidth) ?? defaultSidebarWidth;
}

export function saveSidebarWidth(width: number, jar: CookieJar = documentCookies): void {
  writePrefs({ sidebarWidth: Math.round(width) }, jar);
}

export function loadSidebarHidden(jar: CookieJar = documentCookies): boolean {
  const hidden = readPrefs(jar).sidebarHidden;
  return typeof hidden === "boolean" ? hidden : false;
}

export function saveSidebarHidden(hidden: boolean, jar: CookieJar = documentCookies): void {
  writePrefs({ sidebarHidden: hidden }, jar);
}

export const defaultSplitPercent = 50;

/** Each side of the side by side diff keeps at least a fifth of the width. */
export const clampSplitPercent = (percent: number) => Math.min(80, Math.max(20, Math.round(percent * 10) / 10));

/** The share of the side by side diff's width that the base side takes. */
export function loadSplitPercent(jar: CookieJar = documentCookies): number {
  const percent = finite(readPrefs(jar).splitPercent);
  return percent === undefined ? defaultSplitPercent : clampSplitPercent(percent);
}

export function saveSplitPercent(percent: number, jar: CookieJar = documentCookies): void {
  writePrefs({ splitPercent: clampSplitPercent(percent) }, jar);
}

/** Whether the Finish review dialog last asked for a human review of the pull request. */
export function loadRequestHumanReview(jar: CookieJar = documentCookies): boolean {
  return readPrefs(jar).requestHumanReview === true;
}

export function saveRequestHumanReview(requested: boolean, jar: CookieJar = documentCookies): void {
  writePrefs({ requestHumanReview: requested }, jar);
}

/** Whether the Finish review dialog last asked for a pull request to be opened, on a branch without one. */
export function loadCreatePullRequest(jar: CookieJar = documentCookies): boolean {
  return readPrefs(jar).createPullRequest === true;
}

export function saveCreatePullRequest(requested: boolean, jar: CookieJar = documentCookies): void {
  writePrefs({ createPullRequest: requested }, jar);
}
