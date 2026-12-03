import {
  AgentIcon,
  AgentStatus,
  agentActivity,
  CheckIcon,
  ContextSwitcher,
  ConversationProvider,
  ConversationTab,
  conversationOf,
  draftCount,
  finishSession,
  FinishButton,
  ExoInvestigateIcon,
  FileIcon,
  hasConversation,
  SearchIcon,
  SessionIcon,
  Tabs,
  ThreadCard,
  ToolHeader,
  useTheme,
  type TabItem,
} from "@exo/ui";
import { useCallback, useEffect, useMemo, useState } from "react";
import { api } from "./api/client";
import type { InsightsThread } from "./api/types";
import { markSeen } from "./conversation/seen";
import { useInsightsConversation } from "./conversation/useInsightsConversation";
import { InvestigationTab } from "./investigation/InvestigationTab";
import { EnvChip } from "./investigation/parts";
import { useInsightsData } from "./live/useInsightsData";
import { FinishDialog, ReportTab } from "./report/ReportTab";
import { InsightsSessionTab } from "./session/InsightsSessionTab";

type TabId = "session" | "investigation" | "report" | "conversation";

interface Place {
  tab: TabId;
  investigation: string | null;
}

function placeFromUrl(): Place {
  const params = new URLSearchParams(window.location.search);
  const tab = params.get("tab");
  return {
    tab: tab === "session" || tab === "report" || tab === "conversation" ? tab : "investigation",
    investigation: params.get("investigation"),
  };
}

function urlOf(place: Place): string {
  const params = new URLSearchParams();
  if (place.tab !== "investigation") params.set("tab", place.tab);
  if (place.investigation) params.set("investigation", place.investigation);
  const query = params.toString();
  return `/investigate${query ? `?${query}` : ""}`;
}

/** A thread is answerable once it has a sent comment or a reply from the agent; a thread of drafts only waits to be sent. */
const answerable = (thread: InsightsThread) => thread.comments.some((c) => c.state === "sent");

export function App() {
  const [place, setPlace] = useState<Place>(placeFromUrl);
  const [notice, setNotice] = useState<string | null>(null);
  const [finishing, setFinishing] = useState(false);
  const theme = useTheme();
  const data = useInsightsData(place.investigation);
  const closed = data.session?.closed ?? false;
  const conversation = useInsightsConversation(closed, data.reloadThreads, setNotice);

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

  // With no investigation chosen, the page opens on the newest one.
  const contexts = data.session?.contexts ?? [];
  useEffect(() => {
    if (place.investigation === null && contexts[0]) go({ investigation: contexts[0].id });
  }, [place.investigation, contexts, go]);

  const investigation = data.investigation;

  useEffect(() => {
    if (place.tab === "conversation") markSeen(data.threads);
  }, [place.tab, data.threads]);
  useEffect(() => {
    document.title = investigation ? `${investigation.title} · ExoInvestigate` : "ExoInvestigate";
  }, [investigation]);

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

  const renderThread = (thread: InsightsThread) => (
    <ThreadCard thread={thread} answerable={answerable(thread)} replyNote="Replies go to the agent. You can also answer in the chat." />
  );

  const needsYou = contexts.filter((c) => c.level === "needs-you").length;
  const finished = investigation?.report.outcome !== null && investigation?.report.outcome !== undefined;
  const tabs: TabItem<TabId>[] = [
    {
      id: "session",
      hint: "Every investigation of this session, the ones that need you first",
      label: "Session",
      icon: <SessionIcon />,
      count: contexts.length > 1 || needsYou > 0 ? contexts.length : undefined,
      countTitle: `${contexts.length} investigations in this session`,
    },
    { id: "investigation", hint: "The investigation: its scope, evidence, findings, charts and timeline", label: "Investigation", icon: <SearchIcon /> },
    { id: "report", hint: "The report as it stands, ready to finish and save", label: finished ? "Report" : "Report · draft", icon: <FileIcon /> },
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
          icon={<ExoInvestigateIcon />}
          name="ExoInvestigate"
          switcher={
            <ContextSwitcher
              label="Investigation"
              entries={contexts.map((c) => ({ id: c.id, kind: "Investigation", label: c.label, level: c.level }))}
              current={place.investigation}
              onChange={(id) => go({ investigation: id })}
            />
          }
          summary={investigation?.statusLine}
          facts={investigation && <EnvChip environment={investigation.scope.environment} />}
          theme={theme.choice}
          onThemeChange={theme.setChoice}
          status={<AgentStatus kind={agentActivity({ closed, waiting: data.session?.agentWaiting ?? false, threads })} closedLabel="Session closed" />}
          drafts={drafts}
          readOnly={closed}
          onSend={send}
          actions={
            <FinishButton
              ends="End this session (unfinished investigations stay saved)"
              drafts={drafts}
              finished={data.session?.finished ?? false}
              closed={closed}
              onFinish={async () => {
                try {
                  await finishSession();
                  await data.reload();
                } catch (error) {
                  setNotice(`Could not finish the session. ${error instanceof Error ? error.message : String(error)}`);
                }
              }}
            />
          }
        />
        <Tabs
          tabs={tabs}
          current={place.tab}
          onChange={(tab) => go({ tab })}
          label="ExoInvestigate sections"
          end={
            investigation && !finished && !closed ? (
              <button title="Write the outcome, export the report and close the investigation" type="button" className="finish" onClick={() => setFinishing(true)}>
                <CheckIcon /> Finish investigation
              </button>
            ) : undefined
          }
        />
        {(notice || data.error || data.disconnected) && (
          <div className="banners">
            {data.disconnected && <div className="warning">ExoInvestigate stopped answering. The page reconnects when it is back.</div>}
            {data.error && <div className="warning">{data.error}</div>}
            {notice && (
              <div className="warning">
                {notice}{" "}
                <button title="Hide this message" type="button" className="link-button" onClick={() => setNotice(null)}>
                  Dismiss
                </button>
              </div>
            )}
          </div>
        )}
        {place.tab !== "conversation" && (
          <main className="investigate-main">
            {place.tab === "session" && <InsightsSessionTab contexts={contexts} onOpen={(id) => go({ investigation: id, tab: "investigation" })} onError={setNotice} />}
            {(place.tab === "investigation" || place.tab === "report") && investigation === null && (
              <div className="pane-message">No investigation is open yet. Ask the agent to investigate an issue in ExoInvestigate.</div>
            )}
            {place.tab === "investigation" && investigation && (
              <InvestigationTab investigation={investigation} threads={threads} renderThread={renderThread} readOnly={closed} onError={setNotice} />
            )}
            {place.tab === "report" && investigation && (
              <ReportTab
                investigation={investigation}
                threads={threads}
                renderThread={renderThread}
                readOnly={closed}
                onError={setNotice}
                onFinish={() => setFinishing(true)}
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
                  <button title="Open what this thread is about"
                    type="button"
                    className="link-button item-file"
                    onClick={() => go({ tab: thread.itemType === "report-section" ? "report" : "investigation", investigation: thread.contextId })}
                  >
                    {thread.anchor.title}
                  </button>
                  {thread.anchor.subtitle && <span className="hint">{thread.anchor.subtitle}</span>}
                </>
              )}
              renderThread={renderThread}
              emptyText="Nothing here yet. Start a thread on any finding, evidence, case or chart range with its speech bubble; Claude's replies show here too."
            />
          </main>
        )}
        {finishing && investigation && <FinishDialog investigation={investigation} onClose={() => setFinishing(false)} onError={setNotice} />}
      </div>
    </ConversationProvider>
  );
}
