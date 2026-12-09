import { useCallback, useEffect, useMemo, useRef, useState, type MouseEvent } from "react";
import { CodeLinksProvider, type CodeLinker } from "@exo/ui";
import { api, isReviewClosedError } from "../api/client";
import { prefetchFile, whenIdle } from "../api/contentCache";
import type { Finish, FinishChoices, ReviewMode, Thread } from "../api/types";
import { AzureDevOpsNotice } from "../azureDevOps/AzureDevOpsNotice";
import { isStale, pullRequestTabThreads } from "../azureDevOps/azureDevOps";
import { describeActivity, onBatchSent, onFinished } from "../comments/agentActivity";
import { CommentsProvider, hasText, newEditorKey, unsavedFiles, useCommentsState } from "../comments/CommentsContext";
import { linePointInRow, rangeFromTextSelection } from "../comments/lineSelection";
import { conversationOf, hasConversation, shownThreads } from "../comments/conversation";
import { commentCountsByFile, draftCount, hasActiveComments, threadRange } from "../comments/threads";
import { warmDiffWorker } from "../diff/useDiffFile";
import { HelpOverlay } from "../keyboard/HelpOverlay";
import { QuickStart } from "./QuickStart";
import { useShortcuts } from "../keyboard/shortcuts";
import { allChangesFromSearch, commitFromSearch, tabFromSearch, withAllChanges, withCommits, withSelectedFile } from "../lib/location";
import { loadDiffLayout, saveDiffLayout, type DiffLayout } from "../lib/prefs";
import { useTheme } from "../lib/useColorScheme";
import { placedSteps, StepsProvider } from "../explanations/explanations";
import { PointerProvider, type Pointer } from "../pointers/pointer";
import { ancestorPaths, buildTree, entriesFor, filesInTreeOrder, filterEntries, joinSingleChildFolders, type TreeMode } from "../tree/tree";
import { AgentPointerBar } from "./AgentPointerBar";
import { AllChangesPane } from "./AllChangesPane";
import { buildTabs, type ReviewPanel } from "./buildTabs";
import { CommitsPane } from "./CommitsPane";
import { ConversationPane } from "./ConversationPane";
import { describeError } from "./describeError";
import { FilePane } from "./FilePane";
import { FileTree } from "./FileTree";
import { Header } from "./Header";
import { PullRequestPane } from "./PullRequestPane";
import { replaceUrl } from "./replaceUrl";
import { ReviewBanners } from "./ReviewBanners";
import { Sidebar } from "./Sidebar";
import { Tabs, type ReviewTab } from "./Tabs";
import { useLiveReview } from "./useLiveReview";
import { useSessionReviews } from "./useSessionReviews";
import { usePointer } from "./usePointer";
import { useSidebarLayout } from "./useSidebarLayout";
import { useContentSearch } from "./useContentSearch";
import { useThreadNavigation } from "./useThreadNavigation";

/** A short or full commit id, such as `3052d6e`; it needs a letter and a digit, so a plain number is not one. */
const isCommitId = (code: string) => /^[0-9a-f]{7,40}$/.test(code) && /[a-f]/.test(code) && /[0-9]/.test(code);

export const unauthorizedMessage = "Open this review from the agent's review link first.";

export function ReviewPage({ reviewId }: { reviewId: string }) {
  /** The files tabs share the tree; the other tabs replace the whole workspace. */
  const [panel, setPanel] = useState<ReviewPanel>(() => (tabFromSearch(window.location.search) === "commits" ? "commits" : "files"));
  const [commit, setCommit] = useState<string | null>(() => commitFromSearch(window.location.search));
  const linkCommit = useCallback<CodeLinker>(
    (code) =>
      isCommitId(code)
        ? {
            href: withCommits(window.location.href, true, code),
            title: `Show commit ${code} on the Commits tab`,
            open: () => {
              setPanel("commits");
              setCommit(code);
            },
          }
        : null,
    [],
  );
  const [mode, setMode] = useState<TreeMode>("changed");
  const [filter, setFilter] = useState("");
  const [commentedOnly, setCommentedOnly] = useState(false);
  const [findInFiles, setFindInFiles] = useState(false);
  const [collapsed, setCollapsed] = useState<Set<string>>(() => new Set());
  const [layout, setLayout] = useState<DiffLayout>(() => loadDiffLayout());
  const [allChanges, setAllChanges] = useState(() => allChangesFromSearch(window.location.search));
  const sidebar = useSidebarLayout();
  const theme = useTheme();
  const scheme = theme.scheme;

  const {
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
    setSelected: setLiveSelected,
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
  } = useLiveReview(reviewId, () => setMode("repo"));

  /** Shows one file, leaving All changes. */
  const setSelected = useCallback(
    (path: string) => {
      setAllChanges(false);
      setLiveSelected(path);
    },
    [setLiveSelected],
  );

  useEffect(() => {
    if (review === null) return;
    replaceUrl(allChanges ? withAllChanges(window.location.href) : withSelectedFile(window.location.href, selected));
  }, [review, selected, allChanges]);

  useEffect(() => {
    if (review === null) return;
    replaceUrl(withCommits(window.location.href, panel === "commits", commit));
  }, [review, panel, commit]);

  useEffect(() => {
    const onPopState = () => setAllChanges(allChangesFromSearch(window.location.search));
    window.addEventListener("popstate", onPopState);
    return () => window.removeEventListener("popstate", onPopState);
  }, []);

  useEffect(() => {
    if (selected === null) return;
    setCollapsed((current) => {
      const opened = ancestorPaths(selected).filter((p) => current.has(p));
      if (opened.length === 0) return current;
      const next = new Set(current);
      for (const p of opened) next.delete(p);
      return next;
    });
  }, [selected]);

  const takenOver = review?.takenOver === true;
  const sessionReviews = useSessionReviews(`${review?.finished?.head}:${review?.closed}:${agent.waiting}:${agent.working}:${threads?.length}`);
  const readOnly = closedByEvent || takenOver;

  const reportError = useCallback((message: string) => setActionError(message), [setActionError]);
  const comments = useCommentsState({
    reviewId,
    readOnly,
    refresh: loadThreads,
    refreshExplanations: loadExplanations,
    onError: reportError,
    onClosed: markClosed,
  });

  /** Opens another review of the session, asking first when a comment box holds text that is not saved. */
  const switchReview = (id: string) => {
    if (id === reviewId) return;
    const typing = Object.values(comments.editors).some(hasText);
    if (typing && !window.confirm("Leave this review? The text you typed and did not save is lost.")) return;
    window.location.assign(`/reviews/${encodeURIComponent(id)}`);
  };

  useEffect(() => {
    if (openedReview === null) return;
    setOpenedReview(null);
    switchReview(openedReview);
  }, [openedReview]);

  const switchMode = useCallback(
    async (next: TreeMode) => {
      setMode(next);
      if (next === "repo" && repoPathsRef.current === null) {
        try {
          setRepoPaths((await api.getTree(reviewId)).paths);
        } catch (error) {
          setActionError(`Could not load the repo files. ${describeError(error)}`);
        }
      }
    },
    [reviewId, repoPathsRef, setRepoPaths, setActionError],
  );

  const openFile = useCallback(
    (path: string) => {
      setPanel("files");
      setSelected(path);
      const current = reviewRef.current;
      if (current !== null && !current.files.some((f) => f.path === path)) void switchMode("repo");
    },
    [reviewRef, setSelected, switchMode],
  );

  const { pointer, pointerRef, clearPointer, pickPointer } = usePointer({ selected, setSelected, openFile });
  const [focusedExplanation, setFocusedExplanation] = useState<string | null>(null);
  const clearFocusedExplanation = useCallback(() => setFocusedExplanation(null), []);

  const showPointed = useCallback(
    (next: Pointer) => {
      setPointed(null);
      pickPointer(next);
    },
    [pickPointer, setPointed],
  );

  const openExplanation = useCallback(
    (explanationId: string) => {
      setPointed(null);
      setFocusedExplanation(explanationId);
      setPanel("conversation");
    },
    [setPointed],
  );

  const dismissExplanation = useCallback(
    async (explanationId: string) => {
      try {
        await api.dismissExplanation(reviewId, explanationId);
        setActionError(null);
      } catch (error) {
        if (isReviewClosedError(error)) markClosed();
        else setActionError(`Could not dismiss the explanation. ${describeError(error)}`);
      }
      await loadExplanations();
    },
    [reviewId, loadExplanations, markClosed, setActionError],
  );

  /** Opens a thread's lines, or its file when it has none now. */
  const pickThread = useCallback(
    (thread: Thread) => {
      const range = threadRange(thread);
      if (thread.file === null) setPanel("pullRequest");
      else if (range === null) openFile(thread.file);
      else pickPointer({ file: thread.file, ...range });
    },
    [openFile, pickPointer],
  );

  /** A click on a line outside the pointed range clears it; clicks on threads and step notes do not. */
  const onFilePaneClick = (event: MouseEvent) => {
    const current = pointerRef.current;
    const target = event.target as Element;
    if (current === null || target.closest(".line-extras, .thread, .pointer-missing, .listed-threads")) return;
    const point = linePointInRow(target);
    if (point === null) return;
    if (point.side === current.side && point.line >= current.startLine && point.line <= current.endLine) return;
    clearPointer();
  };

  const toggleViewed = useCallback(
    async (path: string, viewed: boolean) => {
      const setTick = (value: boolean) =>
        setReview((current) =>
          current && { ...current, files: current.files.map((f) => (f.path === path ? { ...f, viewed: value } : f)) },
        );
      setTick(viewed);
      try {
        await api.setViewed(reviewId, path, viewed);
        setActionError(null);
      } catch (error) {
        setTick(!viewed);
        if (isReviewClosedError(error)) markClosed();
        else setActionError(`Could not save the viewed tick. ${describeError(error)}`);
      }
    },
    [reviewId, markClosed, setReview, setActionError],
  );

  const send = useCallback(async () => {
    try {
      const result = await api.send(reviewId);
      forgetFinish();
      setAgent((current) => onBatchSent(current, result.batchId));
      setActionError(null);
    } catch (error) {
      if (isReviewClosedError(error)) markClosed();
      else setActionError(`Could not send the drafts. ${describeError(error)}`);
    }
    await loadThreads();
    await load(false).catch(() => undefined);
  }, [reviewId, load, loadThreads, markClosed, forgetFinish, setAgent, setActionError]);

  const finish = useCallback(async (choices: FinishChoices) => {
    try {
      const result = await api.finish(reviewId, choices);
      const finished: Finish = {
        at: result.finishedAt,
        head: result.head,
        ...(result.requestHumanReview ? { requestHumanReview: true } : {}),
        ...(result.createPullRequest ? { createPullRequest: true } : {}),
      };
      rememberFinish(finished);
      // Comments sent with the finish are work for the agent, which its status events report.
      if (result.sentComments === 0) setAgent(onFinished);
      setActionError(null);
      if (result.sentComments > 0) await loadThreads();
      // Browsers only let a page close a tab it opened itself, so the page stays to show the closed banner otherwise.
      window.close();
    } catch (error) {
      if (isReviewClosedError(error)) markClosed();
      else setActionError(`Could not finish the review. ${describeError(error)}`);
    }
    await load(false).catch(() => undefined);
  }, [reviewId, load, loadThreads, markClosed, rememberFinish, setAgent, setActionError]);

  const reopen = useCallback(async () => {
    try {
      await api.reopen(reviewId);
      clearFinish();
      setAgent((current) => ({ ...current, finished: false }));
      setActionError(null);
    } catch (error) {
      if (isReviewClosedError(error)) markClosed();
      else setActionError(`Could not reopen the review. ${describeError(error)}`);
    }
    await load(false).catch(() => undefined);
  }, [reviewId, load, markClosed, clearFinish, setAgent, setActionError]);

  const openFolder = useCallback(async () => {
    try {
      await api.openFolder(reviewId);
      setActionError(null);
    } catch (error) {
      setActionError(`Could not open the folder. ${describeError(error)}`);
    }
  }, [reviewId, setActionError]);

  const changeReviewMode = useCallback(
    async (next: ReviewMode) => {
      const before = reviewRef.current?.mode;
      setReview((current) => current && { ...current, mode: next });
      try {
        await api.setMode(reviewId, next);
        setActionError(null);
      } catch (error) {
        setReview((current) => current && { ...current, mode: before });
        if (isReviewClosedError(error)) markClosed();
        else setActionError(`Could not switch the code shown. ${describeError(error)}`);
      }
      await load(false).catch(() => undefined);
    },
    [reviewId, load, markClosed, reviewRef, setReview, setActionError],
  );

  const refreshAzureDevOps = useCallback(async () => {
    try {
      await api.refreshAzureDevOps(reviewId);
      setReview((current) => current?.azureDevOps ? { ...current, azureDevOps: { ...current.azureDevOps, loading: true } } : current);
      setActionError(null);
    } catch (error) {
      setActionError(`Could not refresh the pull request comments. ${describeError(error)}`);
    }
  }, [reviewId, setReview, setActionError]);

  // The server refetches old comments only while a page is open, so coming back to the tab catches up at once.
  const refreshingOnReturn = useRef(false);
  useEffect(() => {
    const onBack = () => {
      if (refreshingOnReturn.current) return;
      if (document.visibilityState !== "visible" || !isStale(reviewRef.current?.azureDevOps, Date.now())) return;
      // One return to the tab fires both visibilitychange and focus.
      refreshingOnReturn.current = true;
      void refreshAzureDevOps().finally(() => {
        refreshingOnReturn.current = false;
      });
    };
    document.addEventListener("visibilitychange", onBack);
    window.addEventListener("focus", onBack);
    return () => {
      document.removeEventListener("visibilitychange", onBack);
      window.removeEventListener("focus", onBack);
    };
  }, [refreshAzureDevOps, reviewRef]);

  const selectFile = useCallback(
    (path: string) => {
      setPanel("files");
      setSelected(path);
    },
    [setSelected],
  );

  const changeTab = useCallback(
    (next: ReviewTab) => {
      if (next === "changed" || next === "repo") {
        setPanel("files");
        void switchMode(next);
        return;
      }
      setPanel(next);
      if (pointerRef.current !== null) clearPointer();
    },
    [switchMode, clearPointer, pointerRef],
  );

  const changeLayout = useCallback((next: DiffLayout) => {
    setLayout(next);
    saveDiffLayout(next);
  }, []);

  const toggleFolder = useCallback((path: string) => {
    setCollapsed((current) => {
      const next = new Set(current);
      if (!next.delete(path)) next.add(path);
      return next;
    });
  }, []);

  const allThreads = useMemo(() => threads ?? [], [threads]);
  const [showDismissed, setShowDismissed] = useState(false);
  const codeThreads = useMemo(() => shownThreads(allThreads, showDismissed), [allThreads, showDismissed]);
  const steps = useMemo(() => placedSteps(explanations), [explanations]);
  const unsaved = useMemo(() => unsavedFiles(comments, allThreads, steps), [comments, allThreads, steps]);
  const counts = useMemo(
    () => commentCountsByFile(codeThreads, steps.map(({ step }) => step), unsaved),
    [codeThreads, steps, unsaved],
  );
  const entries = useMemo(() => (review ? entriesFor(mode, review.files, repoPaths) : null), [review, mode, repoPaths]);
  const lowerPaths = useMemo(() => entries?.map((e) => e.path.toLowerCase()) ?? [], [entries]);
  const contentSearch = useContentSearch(reviewId, filter, findInFiles, `${review?.mode}:${review?.head}:${review?.workingTreeVersion}`);
  const tree = useMemo(() => {
    if (!entries) return null;
    const byName = filterEntries(entries, filter, lowerPaths);
    // Find in files adds the files whose content holds the text to those whose path matches.
    const matching =
      contentSearch.state === "done"
        ? (() => {
            const named = new Set(byName.map((e) => e.path));
            return entries.filter((e) => named.has(e.path) || contentSearch.lines.has(e.path));
          })()
        : byName;
    return joinSingleChildFolders(buildTree(commentedOnly ? matching.filter((e) => hasActiveComments(counts.get(e.path))) : matching));
  }, [entries, filter, lowerPaths, commentedOnly, counts, contentSearch]);
  const fileOrder = useMemo(() => (tree ? filesInTreeOrder(tree).map((f) => f.path) : []), [tree]);
  const pullRequestThreads = useMemo(() => pullRequestTabThreads(codeThreads), [codeThreads]);
  const conversation = useMemo(() => conversationOf(allThreads, showDismissed), [allThreads, showDismissed]);

  const openPath = panel === "files" && !allChanges ? selected : null;
  const changedInTreeOrder = useMemo(
    () => (review ? filesInTreeOrder(joinSingleChildFolders(buildTree(entriesFor("changed", review.files, null)))).map((f) => f.change!) : []),
    [review],
  );
  const showAllChanges = useCallback(() => {
    setPanel("files");
    setAllChanges(true);
  }, []);

  // The next file in tree order loads while the developer reads this one, so `j` shows it at once.
  useEffect(() => {
    if (review === null || openPath === null) return;
    const next = fileOrder[fileOrder.indexOf(openPath) + 1];
    const nextChange = next === undefined ? undefined : review.files.find((f) => f.path === next);
    if (nextChange === undefined) return;
    return whenIdle(() => prefetchFile(reviewId, nextChange));
  }, [reviewId, review, openPath, fileOrder]);

  useEffect(() => whenIdle(warmDiffWorker), []);

  const [showHelp, setShowHelp] = useState(false);
  const [showQuickStart, setShowQuickStart] = useState(false);
  const [hint, setHint] = useState<{ text: string; at: number } | null>(null);
  useEffect(() => {
    if (hint === null) return;
    const timer = window.setTimeout(() => setHint(null), 2500);
    return () => window.clearTimeout(timer);
  }, [hint]);

  const { moveThread, moveFile } = useThreadNavigation({ threads: codeThreads, fileOrder, selected, openPath, selectFile });

  const commentOnSelection = () => {
    if (readOnly || openPath === null) return;
    const body = document.querySelector(".file-pane .file-body");
    const range = body ? rangeFromTextSelection(window.getSelection(), body) : null;
    if (range) {
      window.getSelection()?.removeAllRanges();
      comments.startComment({ path: openPath, ...range });
    } else if (comments.pending?.path === openPath) {
      document.querySelector<HTMLTextAreaElement>(".new-thread textarea")?.focus();
    } else {
      setHint({ text: "Select lines first", at: Date.now() });
    }
  };

  useShortcuts({
    nextFile: () => moveFile(1),
    previousFile: () => moveFile(-1),
    nextThread: () => moveThread(1),
    previousThread: () => moveThread(-1),
    toggleViewed: () => {
      const open = review?.files.find((f) => f.path === openPath);
      if (open && !readOnly) void toggleViewed(open.path, !open.viewed);
    },
    comment: commentOnSelection,
    help: () => setShowHelp((shown) => !shown),
    escape: () => {
      if (showHelp) {
        setShowHelp(false);
        return;
      }
      window.getSelection()?.removeAllRanges();
      const pending = comments.pending;
      if (pending) {
        if (!hasText(comments.editors[newEditorKey(pending)])) comments.cancelComment();
        return;
      }
      if (pointerRef.current !== null) clearPointer();
    },
  });

  if (unauthorized && review === null) return <div className="page-message">{unauthorizedMessage}</div>;
  if (loadError && review === null) return <div className="page-message error">{loadError}</div>;
  if (review === null || tree === null) return <div className="page-message">Loading review…</div>;

  const change = review.files.find((f) => f.path === selected) ?? null;
  const drafts = threads === null ? review.draftCount : draftCount(threads);
  const activity = describeActivity(readOnly, agent);
  const { tabs, shownPanel, currentTab } = buildTabs({
    review,
    pullRequestThreadCount: pullRequestThreads.length,
    explanationCount: explanations.length,
    conversation,
    hasConversation: hasConversation(allThreads),
    panel,
    mode,
  });

  return (
    <CodeLinksProvider value={linkCommit}>
    <CommentsProvider value={comments}>
      <PointerProvider value={pointer}>
      <StepsProvider value={steps}>
      <div className={`app${readOnly ? " read-only" : ""}`}>
        <Header
          review={review}
          drafts={drafts}
          activity={activity}
          readOnly={readOnly}
          onSend={send}
          onFinish={finish}
          onReopen={reopen}
          onModeChange={changeReviewMode}
          onOpenFolder={openFolder}
          theme={theme.choice}
          onThemeChange={theme.setChoice}
          onQuickStart={() => setShowQuickStart(true)}
          sessionReviews={sessionReviews}
          onSwitchReview={switchReview}
        />
        <Tabs tabs={tabs} current={currentTab} onChange={changeTab} />
        <AzureDevOpsNotice reviewId={reviewId} status={review.azureDevOps} onRetry={refreshAzureDevOps} />
        <AgentPointerBar
          pointed={pointed}
          onShow={showPointed}
          onOpenExplanation={openExplanation}
          onClose={() => setPointed(null)}
        />
        <ReviewBanners
          readOnly={readOnly}
          takenOver={takenOver}
          finished={Boolean(review.finished)}
          disconnected={disconnected}
          loadError={loadError}
          actionError={actionError}
          onDismissError={() => setActionError(null)}
        />
        {shownPanel === "pullRequest" && (
          <main className="tab-page">
            <PullRequestPane
              threads={pullRequestThreads}
              pullRequest={review.pullRequest}
              azureDevOps={review.azureDevOps}
              onRefresh={refreshAzureDevOps}
              onOpenFile={selectFile}
            />
          </main>
        )}
        {shownPanel === "commits" && (
          <main className="tab-page commits-page">
            <CommitsPane
              reviewId={reviewId}
              head={review.head}
              version={review.workingTreeVersion ?? null}
              reviewFiles={review.files}
              threads={codeThreads}
              layout={layout}
              scheme={scheme}
              refreshToken={refreshToken}
              commit={commit}
              onCommitChange={setCommit}
              onLayoutChange={changeLayout}
              onError={reportError}
            />
          </main>
        )}
        {shownPanel === "conversation" && (
          <main className="tab-page">
            <ConversationPane
              conversation={conversation}
              threads={allThreads}
              explanations={explanations}
              focusedExplanation={focusedExplanation}
              onFocused={clearFocusedExplanation}
              readOnly={readOnly}
              onSend={send}
              onPickThread={pickThread}
              onPickStep={(step) => pickPointer({ file: step.file, side: step.side, startLine: step.startLine, endLine: step.endLine })}
              onDismiss={dismissExplanation}
              showDismissed={showDismissed}
              onShowDismissedChange={setShowDismissed}
            />
          </main>
        )}
        <div className="workspace" hidden={shownPanel !== "files"}>
          <Sidebar
            layout={sidebar}
            filter={filter}
            onFilterChange={setFilter}
            commentedOnly={commentedOnly}
            onCommentedOnlyChange={setCommentedOnly}
            findInFiles={findInFiles}
            onFindInFilesChange={setFindInFiles}
            contentSearch={contentSearch}
            onShowHelp={() => setShowHelp(true)}
          >
            <FileTree
              root={tree}
              mode={mode}
              selected={allChanges ? null : selected}
              collapsed={filter.trim() === "" && !commentedOnly ? collapsed : null}
              commentCounts={counts}
              readOnly={readOnly}
              onSelect={selectFile}
              allChanges={mode === "changed" ? { selected: allChanges, onSelect: showAllChanges } : undefined}
              onToggleFolder={toggleFolder}
              onToggleViewed={toggleViewed}
            />
          </Sidebar>
          <main className="file-pane" onClick={onFilePaneClick}>
            {allChanges ? (
              <AllChangesPane
                reviewId={reviewId}
                files={changedInTreeOrder}
                layout={layout}
                scheme={scheme}
                refreshToken={refreshToken}
                threads={codeThreads}
                readOnly={readOnly}
                onLayoutChange={changeLayout}
                onToggleViewed={toggleViewed}
              />
            ) : selected === null ? (
              <div className="pane-message">{review.files.length === 0 ? "This branch has no changes." : "Select a file."}</div>
            ) : (
              <FilePane
                key={selected}
                reviewId={reviewId}
                path={selected}
                change={change}
                layout={layout}
                scheme={scheme}
                refreshToken={refreshToken}
                threads={codeThreads}
                readOnly={readOnly}
                onLayoutChange={changeLayout}
                onToggleViewed={toggleViewed}
              />
            )}
          </main>
        </div>
        {hint && (
          <div className="toast" role="status">
            {hint.text}
          </div>
        )}
        {showHelp && <HelpOverlay onClose={() => setShowHelp(false)} />}
        {showQuickStart && <QuickStart onClose={() => setShowQuickStart(false)} />}
      </div>
      </StepsProvider>
      </PointerProvider>
    </CommentsProvider>
    </CodeLinksProvider>
  );
}
