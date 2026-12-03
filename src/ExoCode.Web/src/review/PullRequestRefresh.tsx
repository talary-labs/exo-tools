import { useEffect, useState } from "react";
import type { AzureDevOpsStatus } from "../api/types";
import { describeFetchedAt } from "../azureDevOps/azureDevOps";

/** An icon button that fetches the pull request comments again, with when they were last fetched. */
export function PullRequestRefresh({ status, onRefresh }: { status: AzureDevOpsStatus; onRefresh: () => Promise<void> }) {
  const [now, setNow] = useState(() => Date.now());
  const [starting, setStarting] = useState(false);
  const loading = status.loading || starting;

  useEffect(() => {
    setNow(Date.now());
    const timer = window.setInterval(() => setNow(Date.now()), 30_000);
    return () => window.clearInterval(timer);
  }, [status.fetchedAt]);

  const refresh = async () => {
    setStarting(true);
    try {
      await onRefresh();
    } finally {
      setStarting(false);
    }
  };

  const fetched = describeFetchedAt(status.fetchedAt, now);
  const label = loading ? "Refreshing PR comments" : "Refresh PR comments";
  return (
    <span className="pr-refresh">
      <button
        type="button"
        className="icon-button refresh-button"
        disabled={loading}
        aria-busy={loading}
        aria-label={label}
        title={loading ? `${label}…` : `${label} from Azure DevOps. They also refresh every 5 minutes while this page is open.`}
        onClick={() => void refresh()}
      >
        <span className={`refresh-icon${loading ? " spinning" : ""}`} aria-hidden>
          ⟳
        </span>
      </button>
      {fetched && !loading && (
        <span className="fetched-at" title={status.fetchedAt ?? undefined}>
          {fetched}
        </span>
      )}
    </span>
  );
}
