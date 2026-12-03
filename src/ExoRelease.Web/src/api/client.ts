import { getJson, sendJson } from "@exo/ui";
import type { AnchorSnapshot, EarlierSession, FollowUp, Outcome, PipelineList, ReleaseThread, Session, StageLog, Watch } from "./types";

const enc = encodeURIComponent;

export const urls = {
  session: "/api/session",
  events: "/api/events",
  pipelines: (repoId: string) => `/api/repos/${enc(repoId)}/pipelines`,
  refresh: (repoId: string) => `/api/repos/${enc(repoId)}/refresh`,
  stageLog: (repoId: string, stageKey: string) => {
    const [runId, stageId] = splitStageKey(stageKey);
    return `/api/repos/${enc(repoId)}/stages/${runId}/${enc(stageId)}/log`;
  },
  watches: (repoId: string) => `/api/repos/${enc(repoId)}/watches`,
  watch: (watchId: string) => `/api/watches/${enc(watchId)}`,
  earlier: "/api/earlier",
  bringIn: (sessionId: string, watchId: string) => `/api/earlier/${enc(sessionId)}/watches/${enc(watchId)}`,
  followUps: (watchId: string) => `/api/watches/${enc(watchId)}/follow-ups`,
  followUp: (watchId: string, followUpId: string) => `/api/watches/${enc(watchId)}/follow-ups/${enc(followUpId)}`,
  reopen: (watchId: string, stageKey: string) => {
    const [runId, stageId] = splitStageKey(stageKey);
    return `/api/watches/${enc(watchId)}/stages/${runId}/${enc(stageId)}/reopen`;
  },
  threads: "/api/threads",
  threadComments: (threadId: string) => `/api/threads/${enc(threadId)}/comments`,
  threadResolved: (threadId: string) => `/api/threads/${enc(threadId)}/resolved`,
  threadDismiss: (threadId: string) => `/api/threads/${enc(threadId)}/dismiss`,
  comment: (commentId: string) => `/api/comments/${enc(commentId)}`,
  send: "/api/send",
  selection: "/api/selection",
};

/** `884001/StagingDeployment` into its run id and stage identifier. */
export function splitStageKey(stageKey: string): [string, string] {
  const slash = stageKey.indexOf("/");
  return [stageKey.slice(0, slash), stageKey.slice(slash + 1)];
}

export interface NewThread {
  contextId: string;
  itemType: string;
  itemRef: string;
  anchor: AnchorSnapshot;
  body: string;
}

export const api = {
  getSession: () => getJson<Session>(urls.session),
  getPipelines: (repoId: string) => getJson<PipelineList>(urls.pipelines(repoId)),
  refresh: (repoId: string) => sendJson<void>("POST", urls.refresh(repoId)),
  getStageLog: (repoId: string, stageKey: string) => getJson<StageLog>(urls.stageLog(repoId, stageKey)),
  watch: (repoId: string, commit: string | null) => sendJson<Watch>("POST", urls.watches(repoId), { commit }),
  watchPullRequest: (repoId: string, pullRequestId: number) => sendJson<Watch>("POST", urls.watches(repoId), { pullRequestId }),
  getWatch: (watchId: string) => getJson<Watch>(urls.watch(watchId)),
  getEarlier: () => getJson<EarlierSession[]>(urls.earlier),
  bringIn: (sessionId: string, watchId: string) => sendJson<Watch>("POST", urls.bringIn(sessionId, watchId)),
  stopWatch: (watchId: string) => sendJson<void>("DELETE", urls.watch(watchId)),
  addFollowUp: (watchId: string, outcome: Outcome, text: string, changesThings: boolean) =>
    sendJson<FollowUp>("POST", urls.followUps(watchId), { outcome, text, changesThings }),
  updateFollowUp: (watchId: string, followUpId: string, change: { confirmed?: boolean; text?: string }) =>
    sendJson<void>("PUT", urls.followUp(watchId, followUpId), change),
  removeFollowUp: (watchId: string, followUpId: string) => sendJson<void>("DELETE", urls.followUp(watchId, followUpId)),
  reopenCovered: (watchId: string, stageKey: string) => sendJson<void>("POST", urls.reopen(watchId, stageKey)),
  getThreads: () => getJson<{ threads: ReleaseThread[] }>(urls.threads),
  createThread: (thread: NewThread) => sendJson<{ id: string }>("POST", urls.threads, thread),
  reply: (threadId: string, body: string) => sendJson<{ id: string }>("POST", urls.threadComments(threadId), { body }),
  editComment: (commentId: string, body: string) => sendJson<void>("PATCH", urls.comment(commentId), { body }),
  deleteComment: (commentId: string) => sendJson<void>("DELETE", urls.comment(commentId)),
  setResolved: (threadId: string, resolved: boolean) => sendJson<void>("PUT", urls.threadResolved(threadId), { resolved }),
  dismiss: (threadId: string) => sendJson<void>("POST", urls.threadDismiss(threadId)),
  send: () => sendJson<{ batchId: string; commentCount: number }>("POST", urls.send),
  select: (selection: { contextId: string; itemType: string; itemRef: string; anchor: AnchorSnapshot }) =>
    sendJson<void>("PUT", urls.selection, selection),
};
