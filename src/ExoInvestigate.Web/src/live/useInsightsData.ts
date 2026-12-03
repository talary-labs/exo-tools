import { connectLive, serverAnswers } from "@exo/ui";
import { useCallback, useEffect, useRef, useState } from "react";
import { api, urls } from "../api/client";
import type { InsightsThread, Investigation, Session } from "../api/types";

export interface InsightsData {
  session: Session | null;
  threads: InsightsThread[];
  investigation: Investigation | null;
  /** True while the server does not answer, so the page can say so. */
  disconnected: boolean;
  error: string | null;
  reload: () => Promise<void>;
  reloadThreads: () => Promise<void>;
}

/** Everything the page shows for the chosen investigation, read again whenever the server says something changed. */
export function useInsightsData(investigationId: string | null): InsightsData {
  const [session, setSession] = useState<Session | null>(null);
  const [threads, setThreads] = useState<InsightsThread[]>([]);
  const [investigation, setInvestigation] = useState<Investigation | null>(null);
  const [disconnected, setDisconnected] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const chosen = useRef(investigationId);
  chosen.current = investigationId;
  // Reloads overlap when events arrive close together; only the newest one may show its answer.
  const latest = useRef(0);

  const reloadThreads = useCallback(async () => {
    setThreads((await api.getThreads()).threads);
  }, []);

  const reload = useCallback(async () => {
    const request = ++latest.current;
    try {
      const id = chosen.current;
      const [nextSession, nextThreads, nextInvestigation] = await Promise.all([
        api.getSession(),
        api.getThreads(),
        id ? api.getInvestigation(id).catch(() => null) : Promise.resolve(null),
      ]);
      if (request !== latest.current) return;
      setSession(nextSession);
      setThreads(nextThreads.threads);
      setInvestigation(nextInvestigation);
      setError(null);
    } catch (failure) {
      if (request !== latest.current) return;
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }, []);

  useEffect(() => {
    void reload();
  }, [reload, investigationId]);

  useEffect(
    () =>
      connectLive({
        url: urls.events,
        listeners: {
          "session-updated": () => void reload(),
          "threads-updated": () => void reloadThreads(),
          "agent-status": (event) => {
            const data = JSON.parse(event.data) as { agentWaiting?: boolean };
            setSession((current) => (current ? { ...current, agentWaiting: data.agentWaiting ?? current.agentWaiting } : current));
            void reloadThreads();
          },
          "session-closed": () => void reload(),
        },
        serverAnswers: () => serverAnswers(urls.session),
        onDown: () => setDisconnected(true),
        onBack: () => {
          setDisconnected(false);
          void reload();
        },
      }),
    [reload, reloadThreads],
  );

  return { session, threads, investigation, disconnected, error, reload, reloadThreads };
}
