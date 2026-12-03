import { getJson, sendJson } from "@exo/ui";
import type { AnchorSnapshot, Case, EarlierSession, Evidence, Finding, FindingStatus, InsightsThread, Investigation, LinkedId, NextStep, ReportPreview, RowsPage, SavedQuery, Session, Timeline } from "./types";

const enc = encodeURIComponent;

export const urls = {
  session: "/api/session",
  events: "/api/events",
  investigation: (id: string) => `/api/investigations/${enc(id)}`,
  earlier: "/api/earlier",
  bringIn: (id: string) => `/api/investigations/${enc(id)}/bring-in`,
  timeline: (id: string, caseId: string | null) => `/api/investigations/${enc(id)}/timeline${caseId ? `?caseId=${enc(caseId)}` : ""}`,
  confirmScope: (id: string) => `/api/investigations/${enc(id)}/scope/confirm`,
  cases: (id: string) => `/api/investigations/${enc(id)}/cases`,
  findings: (id: string) => `/api/investigations/${enc(id)}/findings`,
  finding: (findingId: string) => `/api/findings/${enc(findingId)}`,
  reportOrder: (id: string) => `/api/investigations/${enc(id)}/report/order`,
  reportSection: (id: string, section: string) => `/api/investigations/${enc(id)}/report/sections/${enc(section)}`,
  report: (id: string, includeUnconfirmed: boolean, includeThreads: boolean) =>
    `/api/investigations/${enc(id)}/report?includeUnconfirmed=${includeUnconfirmed}&includeThreads=${includeThreads}`,
  finish: (id: string) => `/api/investigations/${enc(id)}/finish`,
  reopen: (id: string) => `/api/investigations/${enc(id)}/reopen`,
  nextSteps: (id: string) => `/api/investigations/${enc(id)}/next-steps`,
  nextStep: (id: string, stepId: string) => `/api/investigations/${enc(id)}/next-steps/${enc(stepId)}`,
  rows: (evidenceId: string, offset: number, limit: number, contains: string | null) =>
    `/api/evidence/${enc(evidenceId)}/rows?offset=${offset}&limit=${limit}${contains ? `&contains=${enc(contains)}` : ""}`,
  rerun: (evidenceId: string) => `/api/evidence/${enc(evidenceId)}/rerun`,
  saveQuery: (evidenceId: string) => `/api/evidence/${enc(evidenceId)}/save-query`,
  savedQuery: (queryId: string) => `/api/saved-queries/${enc(queryId)}`,
  threads: "/api/threads",
  threadComments: (threadId: string) => `/api/threads/${enc(threadId)}/comments`,
  threadResolved: (threadId: string) => `/api/threads/${enc(threadId)}/resolved`,
  threadDismiss: (threadId: string) => `/api/threads/${enc(threadId)}/dismiss`,
  comment: (commentId: string) => `/api/comments/${enc(commentId)}`,
  send: "/api/send",
  selection: "/api/selection",
};

export interface NewThread {
  contextId: string;
  itemType: string;
  itemRef: string;
  anchor: AnchorSnapshot;
  body: string;
}

export const api = {
  getSession: () => getJson<Session>(urls.session),
  getInvestigation: (id: string) => getJson<Investigation>(urls.investigation(id)),
  getEarlier: () => getJson<EarlierSession[]>(urls.earlier),
  bringIn: (id: string) => sendJson<Investigation>("POST", urls.bringIn(id)),
  getTimeline: (id: string, caseId: string | null) => getJson<Timeline>(urls.timeline(id, caseId)),
  confirmScope: (id: string, version: number) => sendJson<void>("POST", urls.confirmScope(id), { version }),
  addCase: (id: string, title: string, ids: LinkedId[]) => sendJson<Case>("POST", urls.cases(id), { title, ids }),
  addFinding: (id: string, statement: string, evidenceIds: string[], caseId: string | null) =>
    sendJson<Finding>("POST", urls.findings(id), { statement, evidenceIds, caseId }),
  decideFinding: (findingId: string, change: { status?: FindingStatus; inReport?: boolean }) => sendJson<void>("PUT", urls.finding(findingId), change),
  reorderReport: (id: string, order: string[]) => sendJson<void>("PUT", urls.reportOrder(id), { order }),
  setSection: (id: string, section: string, text: string) => sendJson<void>("PUT", urls.reportSection(id, section), { text }),
  getReport: (id: string, includeUnconfirmed: boolean, includeThreads: boolean) => getJson<ReportPreview>(urls.report(id, includeUnconfirmed, includeThreads)),
  finish: (id: string, outcome: "resolved" | "inconclusive", includeUnconfirmed: boolean, includeThreads: boolean) =>
    sendJson<{ reportFile: string }>("POST", urls.finish(id), { outcome, includeUnconfirmed, includeThreads }),
  reopen: (id: string) => sendJson<void>("POST", urls.reopen(id)),
  addNextStep: (id: string, text: string, changesThings: boolean) => sendJson<NextStep>("POST", urls.nextSteps(id), { text, changesThings }),
  updateNextStep: (id: string, stepId: string, change: { confirmed?: boolean; text?: string }) => sendJson<void>("PUT", urls.nextStep(id, stepId), change),
  removeNextStep: (id: string, stepId: string) => sendJson<void>("DELETE", urls.nextStep(id, stepId)),
  getRows: (evidenceId: string, offset: number, limit: number, contains: string | null = null) =>
    getJson<RowsPage>(urls.rows(evidenceId, offset, limit, contains)),
  rerun: (evidenceId: string) => sendJson<Evidence>("POST", urls.rerun(evidenceId)),
  saveQuery: (evidenceId: string) => sendJson<SavedQuery>("POST", urls.saveQuery(evidenceId)),
  removeSavedQuery: (queryId: string) => sendJson<void>("DELETE", urls.savedQuery(queryId)),
  getThreads: () => getJson<{ threads: InsightsThread[] }>(urls.threads),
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
