import { useCallback, useEffect, useRef, useState } from "react";
import { api, ApiError, urls } from "../api/client";
import type { AgentPointedEvent, AgentStatusEvent, AzureDevOpsUpdatedEvent, Explanation, Finish, Review, Thread } from "../api/types";
import { initialAgentState, onAgentStatus, type AgentState } from "../comments/agentActivity";
import { selectedFileFromSearch } from "../lib/location";
import { describeError } from "./describeError";
import { connectLive } from "./liveConnection";
import { resolveSelection } from "./selection";

const commentsLoadError = "Could not load the comments.";
const explanationsLoadError = "Could not load the explanations.";

/**
 * The review, its threads, explanations and agent status, and what the agent last pointed at, kept current by the server's live events.
 * `onOpensUnchangedFile` runs when the first load opens a file the branch did not change.
 */
export function useLiveReview(reviewId: string, onOpensUnchangedFile: () => void) {
  const [review, setReview] = useState<Review | null>(null);
  const [threads, setThreads] = useState<Thread[] | null>(null);
  const [repoPaths, setRepoPaths] = useState<string[] | null>(null);
  const [selected, setSelected] = useState<string | null>(() => selectedFileFromSearch(window.location.search));
  const [refreshToken, setRefreshToken] = useState(0);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [closedByEvent, setClosedByEvent] = useState(false);
  const [disconnected, setDisconnected] = useState(false);
  const [agent, setAgent] = useState<AgentState>(() => initialAgentState(false));
  const [unauthorized, setUnauthorized] = useState(false);
  const [explanations, setExplanations] = useState<Explanation[]>([]);
  const [pointed, setPointed] = useState<AgentPointedEvent | null>(null);
  const [openedReview, setOpenedReview] = useState<string | null>(null);

  const reviewRef = useRef(review);
  const repoPathsRef = useRef(repoPaths);
  const selectedRef = useRef(selected);
  const onOpensUnchangedFileRef = useRef(onOpensUnchangedFile);
  reviewRef.current = review;
  repoPathsRef.current = repoPaths;
  selectedRef.current = selected;
  onOpensUnchangedFileRef.current = onOpensUnchangedFile;

  const loadCount = useRef(0);
  const finishedLocally = useRef<{ finished: Finish; loadsBefore: number } | null>(null);

  const load = useCallback(
    async (initial: boolean) => {
      try {
        const started = ++loadCount.current;
        let next = await api.getReview(reviewId);
        // A load that started before the finish answered may not carry it yet.
        const finished = finishedLocally.current;
        if (finished && started <= finished.loadsBefore && next.finished === null) next = { ...next, finished: finished.finished };
        const wanted = selectedRef.current;
        let paths = repoPathsRef.current;
        const wantsUnchanged = wanted !== null && !next.files.some((f) => f.path === wanted);
        if (paths !== null || (initial && wantsUnchanged)) {
          paths = (await api.getTree(reviewId)).paths;
        }
        const resolved = resolveSelection(wanted, reviewRef.current, next, paths);
        setReview(next);
        setRepoPaths(paths);
        setSelected(resolved);
        setAgent((current) => {
          // A batch sent before this page loaded still counts as sent.
          const sent = next.waitingBatchId && current.lastSent === null ? { ...current, lastSent: next.waitingBatchId } : current;
          return sent.waiting === next.agentWaiting
            ? sent
            : { ...sent, waiting: next.agentWaiting, working: next.agentWaiting ? false : sent.working };
        });
        setClosedByEvent(next.closed);
        if (initial && resolved !== null && !next.files.some((f) => f.path === resolved)) onOpensUnchangedFileRef.current();
        setRefreshToken((t) => t + 1);
        setLoadError(null);
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) setUnauthorized(true);
        setLoadError(
          error instanceof ApiError && error.status === 404 ? "This review does not exist." : `Could not load the review. ${describeError(error)}`,
        );
        throw error;
      }
    },
    [reviewId],
  );

  // Only the status fields change here, so the open file is not reloaded.
  const loadAzureDevOpsStatus = useCallback(async () => {
    try {
      const next = await api.getReview(reviewId);
      setReview((current) => current && { ...current, pullRequest: next.pullRequest, azureDevOps: next.azureDevOps });
    } catch {
      // The connection banner covers a server that is gone.
    }
  }, [reviewId]);

  const loadThreads = useCallback(async () => {
    try {
      setThreads((await api.getThreads(reviewId)).threads);
      setActionError((current) => (current?.startsWith(commentsLoadError) ? null : current));
    } catch (error) {
      setActionError(`${commentsLoadError} ${describeError(error)}`);
    }
  }, [reviewId]);

  const loadExplanations = useCallback(async () => {
    try {
      setExplanations((await api.getExplanations(reviewId)).explanations);
      setActionError((current) => (current?.startsWith(explanationsLoadError) ? null : current));
    } catch (error) {
      // A review that no longer exists is reported by the review load.
      if (error instanceof ApiError && error.status === 404) return;
      setActionError(`${explanationsLoadError} ${describeError(error)}`);
    }
  }, [reviewId]);

  useEffect(() => {
    load(true).catch(() => undefined);
    void loadThreads();
    void loadExplanations();
  }, [load, loadThreads, loadExplanations]);

  useEffect(() => {
    const onReviewUpdated = () => void load(false).catch(() => undefined);
    const onThreadsUpdated = () => void loadThreads();
    const onExplanationsUpdated = () => void loadExplanations();
    const onPointed = (event: MessageEvent<string>) => setPointed(JSON.parse(event.data) as AgentPointedEvent);
    const onAzureDevOps = (event: MessageEvent<string>) => {
      const data = JSON.parse(event.data) as AzureDevOpsUpdatedEvent;
      setReview((current) =>
        current?.azureDevOps
          ? { ...current, azureDevOps: { ...current.azureDevOps, state: data.state, loading: data.loading } }
          : current,
      );
      void loadAzureDevOpsStatus();
    };
    const onAgent = (event: MessageEvent<string>) => {
      const data = JSON.parse(event.data) as AgentStatusEvent;
      setAgent((current) => onAgentStatus(current, data));
    };
    const onOpened = (event: MessageEvent<string>) => setOpenedReview((JSON.parse(event.data) as { openedId: string }).openedId);
    const onClosed = () => {
      setClosedByEvent(true);
      void load(false).catch(() => undefined);
    };
    return connectLive({
      url: urls.events(reviewId),
      listeners: {
        "review-updated": onReviewUpdated,
        "threads-updated": onThreadsUpdated,
        "explanations-updated": onExplanationsUpdated,
        "agent-pointed": onPointed,
        "azure-devops-updated": onAzureDevOps,
        "agent-status": onAgent,
        "review-closed": onClosed,
        "review-opened": onOpened,
      },
      serverAnswers: () => api.getReview(reviewId).then(() => true, () => false),
      onDown: () => setDisconnected(true),
      onBack: () => {
        setDisconnected(false);
        void load(false).catch(() => undefined);
        void loadThreads();
        void loadExplanations();
      },
    });
  }, [reviewId, load, loadThreads, loadExplanations, loadAzureDevOpsStatus]);

  const markClosed = useCallback(() => {
    setClosedByEvent(true);
    // Reloads the review to learn whether it was closed or taken over.
    void load(false).catch(() => undefined);
  }, [load]);

  /** Shows the finish at once and keeps loads that started before it from undoing it. */
  const rememberFinish = useCallback((finished: Finish) => {
    finishedLocally.current = { finished, loadsBefore: loadCount.current };
    setReview((current) => current && { ...current, finished });
  }, []);

  const forgetFinish = useCallback(() => {
    finishedLocally.current = null;
  }, []);

  /** Shows a reopen at once; the next load confirms it. */
  const clearFinish = useCallback(() => {
    finishedLocally.current = null;
    setReview((current) => current && { ...current, finished: null });
  }, []);

  return {
    review,
    setReview,
    reviewRef,
    threads,
    explanations,
    loadExplanations,
    pointed,
    setPointed,
    openedReview,
    setOpenedReview,
    repoPaths,
    setRepoPaths,
    repoPathsRef,
    selected,
    setSelected,
    agent,
    setAgent,
    closedByEvent,
    disconnected,
    unauthorized,
    loadError,
    actionError,
    setActionError,
    refreshToken,
    load,
    loadThreads,
    markClosed,
    rememberFinish,
    forgetFinish,
    clearFinish,
  };
}
