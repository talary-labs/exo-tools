import { useEffect, useState } from "react";
import { api } from "../api/client";
import type { SessionReview } from "../api/types";

const refreshInterval = 30_000;

// A failed load keeps the last list; the drop-down then still shows this review.
const load = () =>
  Promise.resolve()
    .then(api.listReviews)
    .catch(() => null);

/**
 * Every review of the session, for the header's drop-down; null until the first load answers. Loads again whenever
 * `changed` changes, so this review's own news shows at once, and every 30 seconds for the other reviews.
 */
export function useSessionReviews(changed: string): SessionReview[] | null {
  const [reviews, setReviews] = useState<SessionReview[] | null>(null);

  useEffect(() => {
    let current = true;
    load().then((list) => current && list && setReviews(list));
    return () => {
      current = false;
    };
  }, [changed]);

  useEffect(() => {
    const timer = window.setInterval(() => void load().then((list) => list && setReviews(list)), refreshInterval);
    return () => window.clearInterval(timer);
  }, []);

  return reviews;
}
