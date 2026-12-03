import { AuthorBadge, CommentBody, CommentEditor, CommentView, ThreadCard } from "@exo/ui";
import type { Side, Thread } from "../api/types";
import { shortSha } from "../lib/format";
import { newEditorKey, useComments, type LineData, type PendingComment } from "./CommentsContext";
import { adoStatusLabel, isAzureDevOps } from "../azureDevOps/azureDevOps";
import { StepNote } from "../explanations/StepNote";
import { canResolve, describeLines } from "./threads";
import { isFinished } from "./conversation";
import { useBusy } from "../lib/useBusy";

export { AuthorBadge, CommentBody, CommentEditor, CommentView };

function AdoStatusTag({ thread }: { thread: Thread }) {
  const status = thread.adoStatus ?? "unknown";
  return (
    <span className={`ado-status ado-status-${status}`} title="Status in Azure DevOps">
      {adoStatusLabel[status]}
    </span>
  );
}

const sideLabel = (side: Side) => (side === "base" ? "base" : "branch");

interface ThreadViewProps {
  thread: Thread;
  showLocation?: boolean;
  /** False where the thread's surroundings offer Dismiss, such as the Conversation tab. */
  offerDismiss?: boolean;
}

export function ThreadView({ thread, showLocation = false, offerDismiss = true }: ThreadViewProps) {
  const comments = useComments();
  const [dismissing, runDismiss] = useBusy();
  const ado = isAzureDevOps(thread);
  const canDismiss = offerDismiss && !comments.readOnly && isFinished(thread) && !thread.dismissed;
  const dismissControl = thread.dismissed ? (
    <span className="hint">Dismissed</span>
  ) : (
    canDismiss && (
      <button
        type="button"
        className="link-button"
        disabled={dismissing}
        title="Hide this thread until it gets a new comment"
        onClick={() => void runDismiss(async () => void (await comments.dismissThreads([thread.id])))}
      >
        Dismiss
      </button>
    )
  );
  const sourceTags = ado && (
    <>
      <span className="source-tag">Azure DevOps</span>
      <AdoStatusTag thread={thread} />
    </>
  );
  const folded = comments.isFolded(thread);

  return (
    <ThreadCard
      thread={thread}
      className={thread.outdated ? "outdated" : ""}
      tags={
        folded ? (
          sourceTags
        ) : (
          <>
            {sourceTags}
            {thread.outdated && <span className="outdated-tag">Outdated</span>}
            {thread.notice && <span className="outdated-tag">{thread.notice}</span>}
          </>
        )
      }
      location={showLocation && <ThreadLocation thread={thread} />}
      foldedEnd={dismissControl}
      headerEnd={
        <>
          {dismissControl}
          {ado && thread.url && (
            <a className="ado-link" href={thread.url} target="_blank" rel="noreferrer" title="Open this thread in Azure DevOps in a new tab">
              Open in Azure DevOps ↗
            </a>
          )}
        </>
      }
      answerable={canResolve(thread)}
      replyNote={ado ? "Replies go to the agent, not to Azure DevOps." : undefined}
      resolveTitle={ado ? "Resolves the thread in ExoCode only; Azure DevOps keeps its status" : undefined}
    />
  );
}

function ThreadLocation({ thread }: { thread: Thread }) {
  const anchor = thread.anchor;
  if (anchor === null) return thread.file === null ? null : <span className="thread-location">On the whole file</span>;
  return (
    <span className="thread-location">
      {thread.side ? `${sideLabel(thread.side)} ` : ""}
      {describeLines(anchor.startLine, anchor.endLine)}
      {anchor.file !== thread.file ? ` of ${anchor.file}` : ""} at <code>{shortSha(anchor.commit)}</code>
    </span>
  );
}

/** Threads that cannot sit under a line of the current view, listed above it with their original code. */
export function ListedThreads({ threads }: { threads: Thread[] }) {
  const { isFolded } = useComments();
  if (threads.length === 0) return null;
  return (
    <section className="listed-threads" aria-label="Threads not on a current line">
      {threads.map((thread) => (
        <div key={thread.id} className="listed-thread">
          {thread.anchor?.code && !isFolded(thread) && (
            <pre className="anchor-code">{thread.anchor.code}</pre>
          )}
          <ThreadView thread={thread} showLocation />
        </div>
      ))}
    </section>
  );
}

/** What a diff or code line shows under itself: its threads, explanation steps and the editors of new comments on it. */
export function LineExtras({ data }: { data: LineData }) {
  return (
    <div className="line-extras">
      {data.threads.map((thread) => (
        <ThreadView key={thread.id} thread={thread} />
      ))}
      {data.steps.map((placed) => (
        <StepNote key={`${placed.explanationId}:${placed.step.index}`} placed={placed} />
      ))}
      {data.newComments.map((pending) => (
        <NewCommentEditor key={newEditorKey(pending)} pending={pending} />
      ))}
    </div>
  );
}

function NewCommentEditor({ pending }: { pending: PendingComment }) {
  const comments = useComments();
  return (
    <div className="thread new-thread">
      <div className="thread-header">
        <span className="thread-location">
          New comment on {sideLabel(pending.side)} {describeLines(pending.startLine, pending.endLine)}
        </span>
      </div>
      <CommentEditor
        editorKey={newEditorKey(pending)}
        label="New comment"
        saveLabel="Save draft"
        onSave={(text) => comments.createThread(pending, text)}
        onCancel={() => comments.cancelComment(pending)}
      />
    </div>
  );
}
