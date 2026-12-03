import type { AdoStatus, AzureDevOpsState, AzureDevOpsStatus, Thread } from "../api/types";

export const adoStatusLabel: Record<AdoStatus, string> = {
  active: "Active",
  fixed: "Fixed",
  wontFix: "Won't fix",
  closed: "Closed",
  byDesign: "By design",
  pending: "Pending",
  unknown: "Unknown",
};

export const isAzureDevOps = (thread: Thread) => thread.source === "azure-devops";

/** Statuses that mean the discussion is over in Azure DevOps. */
export const isClosedStatus = (status: AdoStatus | null | undefined) =>
  status === "fixed" || status === "wontFix" || status === "closed" || status === "byDesign";

/** Threads that start folded: resolved in ExoCode, or closed in Azure DevOps. */
export const foldsByDefault = (thread: Thread) => thread.resolved || (isAzureDevOps(thread) && isClosedStatus(thread.adoStatus));

/** Threads listed on the Pull Request tab rather than in a diff. */
export const isPullRequestTabThread = (thread: Thread) => thread.overview === true || thread.file === null;

/** Threads for the Pull Request tab: threads without a file first, then by file and line. */
export function pullRequestTabThreads(threads: Thread[]): Thread[] {
  const order = (t: Thread) => [t.file ?? "", t.anchor?.startLine ?? t.startLine ?? 0] as const;
  return threads.filter(isPullRequestTabThread).sort((a, b) => {
    const [fa, la] = order(a);
    const [fb, lb] = order(b);
    if (fa !== fb) return fa < fb ? -1 : 1;
    return la - lb;
  });
}

const notices: Partial<Record<AzureDevOpsState, string>> = {
  "az-missing": "Install the Azure CLI to see pull request comments.",
  "extension-missing": "Run az extension add --name azure-devops to see pull request comments.",
  "not-logged-in": "Run az login to see pull request comments.",
  "no-pull-request": "No active pull request for this branch.",
};

/** The notice for a state that keeps pull request comments away, or null when there is nothing to say. */
export function noticeFor(status: AzureDevOpsStatus | undefined): string | null {
  if (status === undefined) return null;
  if (status.state === "error") {
    return `The last fetch of pull request comments failed. ${status.message ?? ""}`.trim();
  }
  return notices[status.state] ?? null;
}

/** Whether the repo is on Azure DevOps, so a refresh can do something. */
export const canRefresh = (status: AzureDevOpsStatus | undefined) =>
  status !== undefined && status.state !== "not-azure-devops";

/** How old the pull request comments may get; matches the server's refresh interval. */
export const pullRequestRefreshMs = 5 * 60_000;

/** True when the comments are old enough to fetch again and no fetch is running. */
export const isStale = (status: AzureDevOpsStatus | undefined, now: number) =>
  canRefresh(status) &&
  !status!.loading &&
  status!.fetchedAt !== null &&
  now - Date.parse(status!.fetchedAt) >= pullRequestRefreshMs;

/** "Updated just now", "Updated 5 min ago", "Updated 2 h ago", or null before the first fetch. */
export function describeFetchedAt(fetchedAt: string | null, now: number): string | null {
  if (fetchedAt === null) return null;
  const at = Date.parse(fetchedAt);
  if (Number.isNaN(at)) return null;
  const minutes = Math.floor((now - at) / 60_000);
  if (minutes < 1) return "Updated just now";
  if (minutes < 60) return `Updated ${minutes} min ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `Updated ${hours} h ago`;
  return `Updated ${new Date(at).toLocaleDateString()}`;
}

const dismissKey = (reviewId: string, status: AzureDevOpsStatus) =>
  `exocode:ado-notice:${reviewId}:${status.state}:${status.message ?? ""}`;

/** Whether this notice was dismissed in this browser session; a different state or message shows again. */
export function isNoticeDismissed(reviewId: string, status: AzureDevOpsStatus): boolean {
  try {
    return window.sessionStorage.getItem(dismissKey(reviewId, status)) === "1";
  } catch {
    return false;
  }
}

export function dismissNotice(reviewId: string, status: AzureDevOpsStatus): void {
  try {
    window.sessionStorage.setItem(dismissKey(reviewId, status), "1");
  } catch {
    // Without session storage the notice is only hidden until the page reloads.
  }
}
