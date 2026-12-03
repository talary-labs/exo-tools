import { connectLive, serverAnswers } from "@exo/ui";
import { useCallback, useEffect, useRef, useState } from "react";
import { api, urls } from "../api/client";
import type { PipelineList, ReleaseThread, Session, Watch } from "../api/types";

export interface ReleaseData {
  session: Session | null;
  threads: ReleaseThread[];
  pipelines: PipelineList | null;
  watch: Watch | null;
  /** True while the server does not answer, so the page can say so. */
  disconnected: boolean;
  error: string | null;
  reload: () => Promise<void>;
  reloadThreads: () => Promise<void>;
}

/** Everything the page shows for the chosen repo and watch, read again whenever the server says something changed. */
export function useReleaseData(repoId: string | null, watchId: string | null): ReleaseData {
  const [session, setSession] = useState<Session | null>(null);
  const [threads, setThreads] = useState<ReleaseThread[]>([]);
  const [pipelines, setPipelines] = useState<PipelineList | null>(null);
  const [watch, setWatch] = useState<Watch | null>(null);
  const [disconnected, setDisconnected] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const ids = useRef({ repoId, watchId });
  ids.current = { repoId, watchId };
  // Reloads overlap when events arrive close together; only the newest one may show its answer.
  const latest = useRef(0);

  const reloadThreads = useCallback(async () => {
    setThreads((await api.getThreads()).threads);
  }, []);

  const reload = useCallback(async () => {
    const request = ++latest.current;
    try {
      const { repoId: repo, watchId: watched } = ids.current;
      const [nextSession, nextThreads, nextPipelines, nextWatch] = await Promise.all([
        api.getSession(),
        api.getThreads(),
        repo ? api.getPipelines(repo) : Promise.resolve(null),
        watched ? api.getWatch(watched).catch(() => null) : Promise.resolve(null),
      ]);
      if (request !== latest.current) return;
      setSession(nextSession);
      setThreads(nextThreads.threads);
      setPipelines(nextPipelines);
      setWatch(nextWatch);
      setError(null);
    } catch (failure) {
      if (request !== latest.current) return;
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }, []);

  useEffect(() => {
    void reload();
  }, [reload, repoId, watchId]);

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

  return { session, threads, pipelines, watch, disconnected, error, reload, reloadThreads };
}
