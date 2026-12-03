import { reviewIdFromPath } from "./lib/location";
import { ReviewPage } from "./review/ReviewPage";

export function App() {
  const reviewId = reviewIdFromPath(window.location.pathname);
  if (reviewId === null) {
    return (
      <div className="page-message">
        <h1>ExoCode</h1>
        <p>
          Open a review with <code>exocode open</code>.
        </p>
      </div>
    );
  }
  return <ReviewPage reviewId={reviewId} />;
}
