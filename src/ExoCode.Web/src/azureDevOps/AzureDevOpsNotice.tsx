import { useState } from "react";
import type { AzureDevOpsStatus } from "../api/types";
import { dismissNotice, isNoticeDismissed, noticeFor } from "./azureDevOps";

/** Says why pull request comments are missing, with a retry for after the cause is fixed; dismissible for the browser session. */
export function AzureDevOpsNotice({
  reviewId,
  status,
  onRetry,
}: {
  reviewId: string;
  status: AzureDevOpsStatus | undefined;
  onRetry?: () => Promise<void>;
}) {
  const [dismissedHere, setDismissedHere] = useState<string | null>(null);
  const text = noticeFor(status);
  if (text === null || status === undefined) return null;
  const key = `${status.state}:${status.message ?? ""}`;
  if (dismissedHere === key || isNoticeDismissed(reviewId, status)) return null;

  return (
    <div className={`banner ado-notice ado-notice-${status.state}`} role="status">
      <span className="source-tag">Azure DevOps</span>
      <span className="ado-notice-text">{text}</span>
      {onRetry && (
        <button
          type="button"
          className="link-button banner-dismiss"
          disabled={status.loading}
          title="Fetch the pull request comments from Azure DevOps again"
          onClick={() => void onRetry()}
        >
          Try again
        </button>
      )}
      <button
        type="button"
        className="link-button banner-dismiss"
        title="Hide this notice until the Azure DevOps state changes"
        onClick={() => {
          dismissNotice(reviewId, status);
          setDismissedHere(key);
        }}
      >
        Dismiss
      </button>
    </div>
  );
}
