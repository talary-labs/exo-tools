import type { ContextLevel } from "@exo/ui";
export type FileStatus = "added" | "modified" | "deleted" | "renamed";

export type Side = "base" | "head";

export interface ReviewFile {
  path: string;
  oldPath: string | null;
  status: FileStatus;
  binary: boolean;
  large: boolean;
  baseBlob: string | null;
  headBlob: string | null;
  viewed: boolean;
  openThreads: number;
  hasDrafts: boolean;
  /** True when the working tree content differs from the branch tip; missing from older servers. */
  uncommitted?: boolean;
}

/** When the developer finished the review, and at which branch tip. */
export interface Finish {
  at: string;
  head: string;
  /** True when the developer asked for a human review of the pull request; missing when not. */
  requestHumanReview?: boolean;
  /** True when the developer asked for a pull request to be opened for the branch; missing when not. */
  createPullRequest?: boolean;
  /** The developer's verdict on someone else's pull request; missing when none. */
  outcome?: ReviewOutcome;
}

/** The developer's verdict on someone else's pull request. */
export type ReviewOutcome =
  "approve" | "approveWithComments" | "commentsForAuthor";

/** What the developer asks the agent to do once the review closes; the page sets at most one. */
export interface FinishChoices {
  requestHumanReview?: true;
  createPullRequest?: true;
  outcome?: ReviewOutcome;
}

export interface PullRequestLink {
  id: number;
  title: string;
  url: string;
  isDraft: boolean;
  iteration: number | null;
  sourceCommit: string | null;
  /** True when the pull request's latest iteration is the local branch tip. */
  matchesHead: boolean;
  /** Markdown; null or missing when the pull request has none. */
  description?: string | null;
  createdBy?: string | null;
  /** True when the signed-in Azure DevOps user opened it; null or missing when that is not known. */
  createdByMe?: boolean | null;
}

export type AzureDevOpsState =
  | "ok"
  | "not-azure-devops"
  | "az-missing"
  | "extension-missing"
  | "not-logged-in"
  | "no-pull-request"
  | "error";

export interface AzureDevOpsStatus {
  state: AzureDevOpsState;
  message: string | null;
  fetchedAt: string | null;
  loading: boolean;
}

/** Whether the review shows the working tree or only committed code. */
export type ReviewMode = "workingTree" | "committed";

/** Why the review is in its mode, such as `branch-not-checked-out`. */
export type ReviewModeReason = "branch-not-checked-out" | (string & {});

/** One review of the session, for the header's drop-down. */
export interface SessionReview {
  id: string;
  repoName: string;
  branch: string;
  base: string;
  /** The linked worktree folder the branch is checked out in; null in the repo's main folder. */
  worktree: string | null;
  closed: boolean;
  level: ContextLevel;
}

export interface Review {
  id: string;
  repoName: string;
  repoRoot: string;
  /** The repo's web page; null or missing when its remote has none. */
  repoUrl?: string | null;
  branch: string;
  base: string;
  baseRef: string;
  mergeBase: string;
  head: string;
  baseStale: boolean;
  uncommittedCount: number;
  draftCount: number;
  finished: Finish | null;
  closed: boolean;
  /** True when another ExoCode session took the review over; missing from older servers. */
  takenOver?: boolean;
  agentWaiting: boolean;
  pullRequest: PullRequestLink | null;
  /** Missing from servers that predate pull request threads. */
  azureDevOps?: AzureDevOpsStatus;
  /** Missing from servers that predate working tree reviews, which only show committed code. */
  mode?: ReviewMode;
  modeReason?: ReviewModeReason | null;
  /** Null in committed mode. */
  workingTreeVersion?: string | null;
  /** The oldest sent batch the agent has not taken; missing from older servers. */
  waitingBatchId?: string | null;
  files: ReviewFile[];
}

export interface RepoTree {
  paths: string[];
}

/** The files whose content holds a searched text, in path order. */
export interface SearchResult {
  files: { path: string; lines: number }[];
  /** True when more files matched than the answer lists. */
  truncated: boolean;
}

export interface FileContent {
  path: string;
  side: Side;
  binary: boolean;
  large: boolean;
  size: number;
  content: string | null;
}

export type ThreadSource = "exocode" | "azure-devops";

export type AuthorKind = "developer" | "agent" | "azure-devops";

/** `published` is only used for Azure DevOps comments, which cannot be edited, deleted or sent. */
export type CommentState = "draft" | "sent" | "published";

export interface CommentAuthor {
  kind: AuthorKind;
  name: string;
  isBot?: boolean;
}

/** The comment a thread's first comment answers; `agent-note` on threads saved by older versions. */
export interface ReplyTo {
  source: "agent-note" | (string & {});
  author: string;
  body: string;
}

export interface ThreadComment {
  id: string;
  author: CommentAuthor;
  body: string;
  state: CommentState;
  commit: string | null;
  createdAt: string;
  updatedAt: string;
  replyTo?: ReplyTo | null;
}

export interface ThreadAnchor {
  commit: string;
  file: string;
  startLine: number;
  endLine: number;
  /** Null when the code of an outdated Azure DevOps thread is not available locally. */
  code: string | null;
}

export type AdoStatus =
  | "active"
  | "fixed"
  | "wontFix"
  | "closed"
  | "byDesign"
  | "pending"
  | "unknown";

export interface Thread {
  id: string;
  source: ThreadSource;
  /** Null for a thread on the whole review rather than on a file. */
  file: string | null;
  side: Side | null;
  /** Null while the thread is outdated or has no lines. */
  startLine: number | null;
  endLine: number | null;
  anchor: ThreadAnchor | null;
  outdated: boolean;
  /** True for threads listed on the Pull Request tab; the Azure DevOps fields are null or missing on ExoCode threads. */
  overview?: boolean;
  adoThreadId?: number | null;
  adoStatus?: AdoStatus | null;
  /** The discussion in Azure DevOps. */
  url?: string | null;
  /** Shown on the thread, such as "No longer in the pull request". */
  notice?: string | null;
  /** Resolved in ExoCode, whatever the Azure DevOps status. */
  resolved: boolean;
  /** Hidden from the Done list and the code until the developer shows dismissed threads; a newer comment brings it back. */
  dismissed?: boolean;
  comments: ThreadComment[];
}

export interface ThreadList {
  threads: Thread[];
}

export interface NewThread {
  file: string;
  side: Side;
  startLine: number;
  endLine: number;
  body: string;
}

export interface SendResult {
  batchId: string;
  commentCount: number;
}

export interface FinishResult {
  finishedAt: string;
  head: string;
  /** How many drafts were sent with the finish. */
  sentComments: number;
  requestHumanReview?: boolean;
  createPullRequest?: boolean;
  reviewOutcome?: ReviewOutcome;
}

export interface ReviewUpdatedEvent {
  reviewId: string;
  head: string;
}

export interface ThreadsUpdatedEvent {
  reviewId: string;
  reason:
    | "agent-reply"
    | "resolved"
    | "drafts"
    | "sent"
    | "reanchored"
    | "azure-devops";
}

export interface AgentStatusEvent {
  reviewId: string;
  waiting: boolean;
  lastDeliveredBatchId: string | null;
}

export interface ReviewClosedEvent {
  reviewId: string;
}

export interface AzureDevOpsUpdatedEvent {
  reviewId: string;
  state: AzureDevOpsState;
  loading: boolean;
}

/** A step of an agent explanation: a note on lines of a file, at their current position. */
export interface ExplanationStep {
  index: number;
  file: string;
  side: Side;
  startLine: number;
  endLine: number;
  /** Markdown. */
  note: string;
  /** The code the step was made on. */
  code: string;
  /** True when the lines changed since the step was made; the lines are then the saved ones. */
  changed: boolean;
  /** The thread the developer's reply started, which takes the note's place. */
  threadId: string | null;
}

export interface Explanation {
  id: string;
  title: string;
  /** Markdown. */
  summary: string;
  createdAt: string;
  steps: ExplanationStep[];
}

export interface ExplanationList {
  explanations: Explanation[];
}

/** The agent pointed at lines or explained code, for the page to offer. */
export type AgentPointedEvent =
  | {
      reviewId: string;
      kind: "lines";
      file: string;
      side: Side;
      startLine: number;
      endLine: number;
    }
  | {
      reviewId: string;
      kind: "explanation";
      explanationId: string;
      title: string;
    };

/** A commit of the branch, as the Commits tab lists it. */
export interface Commit {
  sha: string;
  subject: string;
  author: string;
  authoredAt: string;
  fileCount: number;
}

export interface CommitList {
  /** Newest first. */
  commits: Commit[];
  /** Files not committed yet; zero unless the review shows the working tree. */
  uncommittedFiles: number;
  /** The newest commit the developer saw before, null the first time. */
  seen: string | null;
}
