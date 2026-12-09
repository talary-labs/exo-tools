import type {
  CommitList,
  ExplanationList,
  FinishChoices,
  FinishResult,
  FileContent,
  NewThread,
  RepoTree,
  SearchResult,
  Review,
  ReviewFile,
  ReviewMode,
  SendResult,
  SessionReview,
  Side,
  Thread,
  ThreadComment,
  ThreadList,
} from "./types";

import { ApiError, getJson, sendJson } from "@exo/ui";

export { ApiError };

/** The review takes no more changes: the agent closed it, or another session took it over. */
export const isReviewClosedError = (error: unknown) =>
  error instanceof ApiError && error.status === 409 && (error.code === "review-closed" || error.code === "review-taken-over");

const reviewBase = (id: string) => `/api/reviews/${encodeURIComponent(id)}`;

export const urls = {
  reviews: () => "/api/reviews",
  review: (id: string) => reviewBase(id),
  tree: (id: string) => `${reviewBase(id)}/tree`,
  content: (id: string, path: string, side: Side, force: boolean, blob?: string) =>
    `${reviewBase(id)}/content?${new URLSearchParams({ path, side, force: String(force), ...(blob ? { blob } : {}) })}`,
  image: (id: string, path: string, side: Side, blob?: string) =>
    `${reviewBase(id)}/image?${new URLSearchParams({ path, side, ...(blob ? { blob } : {}) })}`,
  search: (id: string, text: string) => `${reviewBase(id)}/search?${new URLSearchParams({ text })}`,
  commits: (id: string) => `${reviewBase(id)}/commits`,
  commitFiles: (id: string, sha: string) => `${reviewBase(id)}/commits/${encodeURIComponent(sha)}/files`,
  commitsSeen: (id: string) => `${reviewBase(id)}/commits/seen`,
  viewed: (id: string) => `${reviewBase(id)}/viewed`,
  mode: (id: string) => `${reviewBase(id)}/mode`,
  openFolder: (id: string) => `${reviewBase(id)}/folder/open`,
  events: (id: string) => `/api/events?${new URLSearchParams({ review: id })}`,
  threads: (id: string) => `${reviewBase(id)}/threads`,
  threadComments: (id: string, threadId: string) => `${reviewBase(id)}/threads/${encodeURIComponent(threadId)}/comments`,
  threadResolved: (id: string, threadId: string) => `${reviewBase(id)}/threads/${encodeURIComponent(threadId)}/resolved`,
  threadDismiss: (id: string, threadId: string) => `${reviewBase(id)}/threads/${encodeURIComponent(threadId)}/dismiss`,
  comment: (id: string, commentId: string) => `${reviewBase(id)}/comments/${encodeURIComponent(commentId)}`,
  explanations: (id: string) => `${reviewBase(id)}/explanations`,
  explanation: (id: string, explanationId: string) => `${reviewBase(id)}/explanations/${encodeURIComponent(explanationId)}`,
  stepReply: (id: string, explanationId: string, index: number) =>
    `${reviewBase(id)}/explanations/${encodeURIComponent(explanationId)}/steps/${index}/reply`,
  send: (id: string) => `${reviewBase(id)}/send`,
  finish: (id: string) => `${reviewBase(id)}/finish`,
  reopen: (id: string) => `${reviewBase(id)}/reopen`,
  azureDevOpsRefresh: (id: string) => `${reviewBase(id)}/azure-devops/refresh`,
};

export const api = {
  listReviews: () => getJson<SessionReview[]>(urls.reviews()),
  getReview: (id: string) => getJson<Review>(urls.review(id)),
  getTree: (id: string) => getJson<RepoTree>(urls.tree(id)),
  getContent: (id: string, path: string, side: Side, force = false, blob?: string) =>
    getJson<FileContent>(urls.content(id, path, side, force, blob)),
  search: (id: string, text: string) => getJson<SearchResult>(urls.search(id, text)),
  getCommits: (id: string) => getJson<CommitList>(urls.commits(id)),
  getCommitFiles: (id: string, sha: string) => getJson<ReviewFile[]>(urls.commitFiles(id, sha)),
  seeCommits: async (id: string, commit: string) => {
    await sendJson<void>("PUT", urls.commitsSeen(id), { commit });
  },
  setViewed: async (id: string, path: string, viewed: boolean) => {
    await sendJson<void>("PUT", urls.viewed(id), { path, viewed });
  },
  setMode: async (id: string, mode: ReviewMode) => {
    await sendJson<void>("PUT", urls.mode(id), { mode });
  },
  openFolder: async (id: string) => {
    await sendJson<void>("POST", urls.openFolder(id));
  },
  getThreads: (id: string) => getJson<ThreadList>(urls.threads(id)),
  createThread: (id: string, thread: NewThread) => sendJson<Thread>("POST", urls.threads(id), thread),
  reply: (id: string, threadId: string, body: string) =>
    sendJson<ThreadComment>("POST", urls.threadComments(id, threadId), { body }),
  editComment: (id: string, commentId: string, body: string) =>
    sendJson<ThreadComment>("PATCH", urls.comment(id, commentId), { body }),
  deleteComment: async (id: string, commentId: string) => {
    await sendJson<void>("DELETE", urls.comment(id, commentId));
  },
  setResolved: async (id: string, threadId: string, resolved: boolean) => {
    await sendJson<void>("PUT", urls.threadResolved(id, threadId), { resolved });
  },
  dismissThread: async (id: string, threadId: string) => {
    await sendJson<void>("POST", urls.threadDismiss(id, threadId));
  },
  getExplanations: (id: string) => getJson<ExplanationList>(urls.explanations(id)),
  dismissExplanation: async (id: string, explanationId: string) => {
    await sendJson<void>("DELETE", urls.explanation(id, explanationId));
  },
  replyToStep: (id: string, explanationId: string, index: number, body: string) =>
    sendJson<Thread>("POST", urls.stepReply(id, explanationId, index), { body }),
  send: (id: string) => sendJson<SendResult>("POST", urls.send(id)),
  finish: (id: string, choices: FinishChoices = {}) =>
    sendJson<FinishResult>("POST", urls.finish(id), Object.keys(choices).length > 0 ? choices : undefined),
  reopen: async (id: string) => {
    await sendJson<void>("POST", urls.reopen(id));
  },
  refreshAzureDevOps: (id: string) => sendJson<{ loading: boolean }>("POST", urls.azureDevOpsRefresh(id)),
};
