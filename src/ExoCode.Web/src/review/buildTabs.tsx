import type { Review } from "../api/types";
import type { TreeMode } from "../tree/tree";
import type { Conversation } from "../comments/conversation";
import { plural } from "../lib/format";
import { AgentIcon, CommitIcon, FileDiffIcon, FolderIcon, PullRequestIcon } from "./icons";
import type { ReviewTab, TabItem } from "./Tabs";

export type ReviewPanel = "files" | "commits" | "pullRequest" | "conversation";

interface TabsInput {
  review: Review;
  pullRequestThreadCount: number;
  explanationCount: number;
  conversation: Conversation;
  /** True when a thread holds a draft, a sent comment or an agent reply. */
  hasConversation: boolean;
  panel: ReviewPanel;
  mode: TreeMode;
}

/** The tabs the review shows, the panel actually shown, and the tab that marks it. */
export function buildTabs({ review, pullRequestThreadCount, explanationCount, conversation, hasConversation, panel, mode }: TabsInput) {
  const showPullRequestTab = review.pullRequest !== null || pullRequestThreadCount > 0;
  const showConversationTab = hasConversation || explanationCount > 0 || panel === "conversation";
  const { drafts, sent, waiting, done } = conversation;
  const conversationCount = explanationCount + drafts.length + sent.length + waiting.length + done.length;
  const shownPanel: ReviewPanel = panel === "pullRequest" && !showPullRequestTab ? "files" : panel;
  const changed = review.files.length;
  const tabs: TabItem[] = [
    {
      id: "changed",
      label: "Changed Files",
      hint: "The files this branch changes, with their diffs and threads",
      icon: <FileDiffIcon />,
      count: changed,
      countTitle: `${changed} ${changed === 1 ? "file" : "files"} changed on this branch`,
    },
    { id: "repo", label: "Whole Repo", hint: "Every file of the repo, to read or comment on any of them", icon: <FolderIcon /> },
    { id: "commits", label: "Commits", hint: "The branch's commits, newest first, to see what each one changed", icon: <CommitIcon /> },
    ...(showConversationTab
      ? [
          {
            id: "conversation" as const,
            label: "Conversation",
            hint: "The agent's explanations and every thread: drafts, sent, waiting for you and done",
            icon: <AgentIcon />,
            count: conversationCount,
            countTitle: [
              plural(explanationCount, "explanation", "explanations"),
              plural(drafts.length, "draft", "drafts") + " to send",
              plural(sent.length, "thread", "threads") + " with the agent",
              plural(waiting.length, "thread", "threads") + " waiting for you",
              plural(done.length, "thread", "threads") + " done",
            ].join(", "),
          },
        ]
      : []),
    ...(showPullRequestTab
      ? [
          {
            id: "pullRequest" as const,
            label: "Pull Request",
            hint: "The pull request's description and its Azure DevOps comment threads",
            icon: <PullRequestIcon />,
            count: pullRequestThreadCount,
            countTitle: `${pullRequestThreadCount} pull request comment ${pullRequestThreadCount === 1 ? "thread" : "threads"} shown on this tab, not in a file`,
          },
        ]
      : []),
  ];
  const currentTab: ReviewTab = shownPanel === "files" ? mode : shownPanel;
  return { tabs, shownPanel, currentTab };
}

