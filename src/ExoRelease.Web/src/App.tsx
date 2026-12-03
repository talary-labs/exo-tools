import {
  AgentIcon,
  AgentStatus,
  agentActivity,
  ContextSwitcher,
  ConversationProvider,
  ConversationTab,
  conversationOf,
  draftCount,
  finishSession,
  FinishButton,
  ExoReleaseIcon,
  hasConversation,
  PipelineIcon,
  PullRequestIcon,
  SessionIcon,
  Tabs,
  ThreadCard,
  ToolHeader,
  useTheme,
  type TabItem,
} from "@exo/ui";
import { useCallback, useEffect, useMemo, useState } from "react";
import { api } from "./api/client";
import type { ReleaseThread } from "./api/types";
import { useReleaseConversation } from "./conversation/useReleaseConversation";
import { useReleaseData } from "./live/useReleaseData";
import { markSeen } from "./conversation/seen";
import { PipelinesTab } from "./pipelines/PipelinesTab";
import { ReleaseSessionTab } from "./session/ReleaseSessionTab";
import { currentEntry, parseEntryId, switcherEntries } from "./session/switcherEntries";
import { ChangeTab } from "./watch/ChangeTab";
import { WatchPage } from "./watch/WatchPage";

type TabId = "session" | "change" | "pipelines" | "conversation";

interface Place {
  tab: TabId;
  repo: string | null;
  watch: string | null;
}

function placeFromUrl(): Place {
  const params = new URLSearchParams(window.location.search);
  const tab = params.get("tab");
  return {
    tab: tab === "session" || tab === "pipelines" || tab === "conversation" ? tab : "change",
    repo: params.get("repo"),
    watch: params.get("watch"),
  };
}

function urlOf(place: Place): string {
  const params = new URLSearchParams();
  if (place.tab !== "change") params.set("tab", place.tab);
  if (place.repo) params.set("repo", place.repo);
  if (place.watch) params.set("watch", place.watch);
  const query = params.toString();
  return `/release${query ? `?${query}` : ""}`;
}

/** A thread is answerable once it has a sent comment or a reply from the agent; a thread of drafts only waits to be sent. */
const answerable = (thread: ReleaseThread) => thread.comments.some((c) => c.state === "sent");

export function App() {
  const [place, setPlace] = useState<Place>(placeFromUrl);
  const [notice, setNotice] = useState<string | null>(null);
  const theme = useTheme();
  const data = useReleaseData(place.repo, place.watch);
  const selectedWatch = place.watch;
  const closed = data.session?.closed ?? false;
  const conversation = useReleaseConversation(closed, data.reloadThreads, setNotice);

  const go = useCallback((next: Partial<Place>) => {
    setPlace((current) => {
      const merged = { ...current, ...next };
      window.history.pushState(null, "", urlOf(merged));
      return merged;
    });
  }, []);

  useEffect(() => {
    const onPop = () => setPlace(placeFromUrl());
    window.addEventListener("popstate", onPop);
    return () => window.removeEventListener("popstate", onPop);
  }, []);

  // With no repo chosen, the page opens on the first repo of the session.
  const contexts = data.session?.contexts ?? [];
  useEffect(() => {
    if (place.repo === null && contexts[0]) go({ repo: contexts[0].id });
  }, [place.repo, contexts, go]);

  const repo = contexts.find((c) => c.id === place.repo) ?? null;
  const entries = useMemo(() => switcherEntries(contexts), [contexts]);

  // The Change tab shows the watch in the address, else the repo's first watch.
  const firstWatch = repo?.watches[0]?.id ?? null;
  useEffect(() => {
    if (place.tab === "change" && place.watch === null && firstWatch !== null) {
      setPlace((current) => {
        const next = { ...current, watch: firstWatch };
        window.history.replaceState(null, "", urlOf(next));
        return next;
      });
    }
  }, [place.tab, place.watch, firstWatch]);

  // Looking at the Conversation tab counts as reading every thread on it.
  useEffect(() => {
    if (place.tab === "conversation") markSeen(data.threads);
  }, [place.tab, data.threads]);
  useEffect(() => {
    document.title = repo ? `${repo.label} · ExoRelease` : "ExoRelease";
  }, [repo]);

  const threads = data.threads;
  const grouped = useMemo(() => conversationOf(threads), [threads]);
  const drafts = draftCount(threads);
  const send = async () => {
    try {
      await api.send();
      await data.reloadThreads();
    } catch (error) {
      setNotice(`Could not send. ${error instanceof Error ? error.message : String(error)}`);
    }
  };

  /** Runs a page action, saying in the warnings what failed instead of failing silently. */
  const attempt = (what: string, action: () => Promise<void>) => async () => {
    try {
      await action();
    } catch (error) {
      setNotice(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
    }
  };

  const renderThread = (thread: ReleaseThread) => (
    <ThreadCard thread={thread} answerable={answerable(thread)} replyNote="Replies go to the agent. You can also answer in the chat." />
  );

  const needsYou = contexts.filter((c) => c.level === "needs-you").length;
  const watched = contexts.reduce((sum, c) => sum + c.watches.length, 0);
  const tabs: TabItem<TabId>[] = [
    {
      id: "session",
      hint: "Every repo of this session, the ones that need you first",
      label: "Session",
      icon: <SessionIcon />,
      count: contexts.length > 1 || needsYou > 0 ? contexts.length : undefined,
      countTitle: `${contexts.length} repos in this session`,
    },
    { id: "change", hint: "The change you watch, from its pull request to Prod, and the other changes watched in the repo", label: "Change", icon: <PullRequestIcon /> },
    { id: "pipelines", hint: "Every pipeline of the repo with its newest run", label: "Repo pipelines", icon: <PipelineIcon /> },
    {
      id: "conversation",
      hint: "Every thread with the agent: drafts, sent, waiting for you and done",
      label: "Conversation",
      icon: <AgentIcon />,
      count: hasConversation(threads) ? grouped.drafts.length + grouped.sent.length + grouped.waiting.length + grouped.done.length : undefined,
      countTitle: "Threads with the agent",
    },
  ];

  return (
    <ConversationProvider value={conversation}>
      <div className="app">
        <ToolHeader
          icon={<ExoReleaseIcon />}
          name="ExoRelease"
          switcher={
            <ContextSwitcher
              label="Change"
              entries={entries}
              current={currentEntry(entries, place.repo, place.watch)}
              onChange={(id) => go({ ...parseEntryId(id), tab: "change" })}
            />
          }
          summary={`Session: watching ${watched} ${watched === 1 ? "change" : "changes"}`}
          theme={theme.choice}
          onThemeChange={theme.setChoice}
          status={<AgentStatus kind={agentActivity({ closed, waiting: data.session?.agentWaiting ?? false, threads })} closedLabel="Session closed" />}
          drafts={drafts}
          readOnly={closed}
          onSend={send}
          actions={
            <FinishButton
              ends={watched === 0 ? "Close ExoRelease" : `Stop watching ${watched} ${watched === 1 ? "change" : "changes"}`}
              drafts={drafts}
              finished={data.session?.finished ?? false}
              closed={closed}
              onFinish={attempt("finish the session", async () => {
                await finishSession();
                await data.reload();
              })}
            />
          }
        />
        <Tabs tabs={tabs} current={place.tab} onChange={(tab) => go({ tab })} label="ExoRelease sections" />
        {(notice || data.error || data.disconnected) && (
          <div className="banners">
            {data.disconnected && <div className="warning">ExoRelease stopped answering. The page reconnects when it is back.</div>}
            {data.error && <div className="warning">{data.error}</div>}
            {notice && (
              <div className="warning">
                {notice}{" "}
                <button type="button" className="link-button" title="Hide this message" onClick={() => setNotice(null)}>
                  Dismiss
                </button>
              </div>
            )}
          </div>
        )}
        {place.tab !== "conversation" && (
          <main className="release-main">
            {place.tab === "session" && (
              <ReleaseSessionTab
                contexts={contexts}
                onOpenRepo={(id) => go({ repo: id, watch: null, tab: "change" })}
                onOpenWatch={(id, watch) => go({ repo: id, watch, tab: "change" })}
              />
            )}
            {place.tab !== "session" && repo === null && (
              <div className="pane-message">No repo is open yet. Ask the agent to open ExoRelease for a repo.</div>
            )}
            {place.tab === "change" && repo !== null && (
              <ChangeTab
                repo={repo}
                watch={data.watch?.id === selectedWatch ? data.watch : null}
                selectedId={selectedWatch}
                readOnly={closed}
                onSelect={(watch) => go({ watch })}
                onBringIn={(sessionId, watchId) =>
                  attempt("bring the watch here", async () => {
                    const watch = await api.bringIn(sessionId, watchId);
                    await data.reload();
                    go({ watch: watch.id });
                  })()
                }
                onWatchPullRequest={(pullRequestId) =>
                  attempt("watch the pull request", async () => {
                    const watch = await api.watchPullRequest(repo.id, pullRequestId);
                    await data.reload();
                    go({ watch: watch.id });
                  })()
                }
              >
                {data.watch && (
                  <WatchPage
                    watch={data.watch}
                    contextId={repo.id}
                    threads={threads}
                    readOnly={closed}
                    onChanged={data.reload}
                    onError={setNotice}
                    renderThread={renderThread}
                  />
                )}
              </ChangeTab>
            )}
            {place.tab === "pipelines" && repo !== null && (
              <PipelinesTab
                repo={repo}
                pipelines={data.pipelines}
                threads={threads}
                readOnly={closed}
                onOpenWatch={(watch) => go({ watch, tab: "change" })}
                onWatchRun={(row) =>
                  attempt("watch the change", async () => {
                    const watch = await api.watch(repo.id, row.commit);
                    await data.reload();
                    go({ watch: watch.id, tab: "change" });
                  })()
                }
                onRefresh={attempt("refresh the pipelines", async () => {
                  await api.refresh(repo.id);
                  await data.reload();
                })}
                renderThread={renderThread}
              />
            )}
          </main>
        )}
        {place.tab === "conversation" && (
          <main className="tab-page">
            <ConversationTab
              conversation={grouped}
              readOnly={closed}
              onSend={send}
              contexts={contexts}
              describe={(thread) => thread.anchor.title}
              renderHead={(thread) => (
                <>
                  <button
                    type="button"
                    className="link-button item-file"
                    title="Open what this thread is about"
                    onClick={() => {
                      const watchId = thread.itemType === "watch" ? thread.itemRef : thread.itemType === "stage" ? thread.itemRef.split("/")[0]! : null;
                      go({ tab: watchId ? "change" : "pipelines", repo: thread.contextId, watch: watchId });
                    }}
                  >
                    {thread.anchor.title}
                  </button>
                  {thread.anchor.subtitle && <span className="hint">{thread.anchor.subtitle}</span>}
                </>
              )}
              renderThread={renderThread}
              emptyText="Nothing here yet. Start a thread on any stage, pipeline or change with its speech bubble; Claude's replies show here too."
            />
          </main>
        )}
      </div>
    </ConversationProvider>
  );
}
