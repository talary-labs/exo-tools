interface ReviewBannersProps {
  readOnly: boolean;
  takenOver: boolean;
  finished: boolean;
  disconnected: boolean;
  loadError: string | null;
  actionError: string | null;
  onDismissError: () => void;
}

/** The banners for a review that moved, finished or closed, a server that is gone, and a failed load or action. */
export function ReviewBanners({ readOnly, takenOver, finished, disconnected, loadError, actionError, onDismissError }: ReviewBannersProps) {
  return (
    <>
      {readOnly && takenOver && (
        <div className="banner closed" role="status">
          <strong>Review moved.</strong> Another ExoCode session took this review over, and its page has the comments
          now. You can still read the files and threads here, but comments, sending and finishing are turned off.
        </div>
      )}
      {readOnly && !takenOver && finished && (
        <div className="banner closed" role="status">
          <strong>Review finished and closed.</strong> You can close this tab.
        </div>
      )}
      {readOnly && !takenOver && !finished && (
        <div className="banner closed" role="status">
          <strong>Review closed.</strong> The agent closed this review. You can still read the files and threads, but
          comments, sending and finishing are turned off.
        </div>
      )}
      {disconnected && (
        <div className="banner error" role="alert">
          ExoCode is not running. The page will reload the review when it comes back.
        </div>
      )}
      {!disconnected && (loadError || actionError) && (
        <div className="banner error">
          {actionError ?? loadError}
          {actionError && (
            <button type="button" className="link-button banner-dismiss" title="Hide this error" onClick={onDismissError}>
              Dismiss
            </button>
          )}
        </div>
      )}
    </>
  );
}
