import { RichText } from "../lib/RichText";
import type { AzureDevOpsStatus, PullRequestLink, Side, Thread } from "../api/types";
import { canRefresh } from "../azureDevOps/azureDevOps";
import { useComments } from "../comments/CommentsContext";
import { ThreadView } from "../comments/ThreadView";
import { describeLines } from "../comments/threads";
import { PullRequestRefresh } from "./PullRequestRefresh";

interface PullRequestPaneProps {
  /** The threads to list, in order, as chosen by `pullRequestTabThreads`. */
  threads: Thread[];
  pullRequest: PullRequestLink | null;
  /** Missing from servers that predate pull request threads. */
  azureDevOps?: AzureDevOpsStatus;
  onRefresh: () => Promise<void>;
  onOpenFile: (path: string) => void;
}

const sideLabel = (side: Side) => (side === "base" ? "base" : "branch");

/**
 * The pull request's description and its comments that are not on a line of code. Without a pull request, only
 * comments kept from one that was closed are listed.
 */
export function PullRequestPane({ threads, pullRequest, azureDevOps, onRefresh, onOpenFile }: PullRequestPaneProps) {
  return (
    <>
      {pullRequest && (
        <section className="tab-section">
          <h2>PR Description</h2>
          <div className="pr-description">
            <a
              className="pr-description-title"
              href={pullRequest.url}
              target="_blank"
              rel="noreferrer"
              title="Open the pull request in Azure DevOps in a new tab"
            >
              PR {pullRequest.id}: {pullRequest.title}
            </a>
            {pullRequest.createdBy && <div className="hint">Opened by {pullRequest.createdBy}</div>}
            {pullRequest.description ? (
              <div className="comment-body">
                <RichText text={pullRequest.description} />
              </div>
            ) : (
              <div className="hint">No description.</div>
            )}
          </div>
        </section>
      )}
      <section className="tab-section">
        <div className="tab-section-head">
          <h2>PR Comments</h2>
          {canRefresh(azureDevOps) && <PullRequestRefresh status={azureDevOps!} onRefresh={onRefresh} />}
        </div>
        {threads.length === 0 ? (
          <div className="pane-message">No comments on the pull request.</div>
        ) : (
          <ThreadList threads={threads} onOpenFile={onOpenFile} />
        )}
      </section>
    </>
  );
}

function ThreadList({ threads, onOpenFile }: { threads: Thread[]; onOpenFile: (path: string) => void }) {
  const { isFolded } = useComments();
  return (
    <ul className="item-list">
      {threads.map((thread) => (
        <li key={thread.id} className="item">
          <div className="item-location">
            {thread.file === null ? (
              <span className="item-pr">Pull request</span>
            ) : (
              <button
                type="button"
                className="link-button item-file"
                title="Open this file in Changed Files"
                onClick={() => onOpenFile(thread.file!)}
              >
                {thread.file}
              </button>
            )}
            <LinesLabel thread={thread} />
          </div>
          {thread.anchor?.code && !isFolded(thread) && (
            <pre className="anchor-code">{thread.anchor.code}</pre>
          )}
          <ThreadView thread={thread} />
        </li>
      ))}
    </ul>
  );
}

function LinesLabel({ thread }: { thread: Thread }) {
  const range =
    thread.startLine !== null && thread.endLine !== null && !thread.outdated
      ? { start: thread.startLine, end: thread.endLine }
      : thread.anchor
        ? { start: thread.anchor.startLine, end: thread.anchor.endLine }
        : null;
  if (thread.file === null) return null;
  if (range === null) return <span className="hint">whole file</span>;
  return (
    <span className="hint">
      {thread.side ? `${sideLabel(thread.side)} ` : ""}
      {describeLines(range.start, range.end)}
    </span>
  );
}
