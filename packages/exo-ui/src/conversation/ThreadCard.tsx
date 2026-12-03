import type { ReactNode } from "react";
import { AuthorBadge, CommentEditor, CommentView } from "./CommentParts";
import { replyEditorKey, useConversation } from "./ConversationContext";
import { deliveryOf } from "./delivery";
import type { ExoThread } from "./types";

interface ThreadCardProps<TThread extends ExoThread> {
  thread: TThread;
  /** Tags before the location, such as where the thread came from. */
  tags?: ReactNode;
  /** Where the thread sits, shown in the header when the thread is listed away from its anchor. */
  location?: ReactNode;
  /** Shown at the right of the header, such as a link to the thread elsewhere. */
  headerEnd?: ReactNode;
  /** Shown at the right of the folded row, beside the button that opens the thread. */
  foldedEnd?: ReactNode;
  /** Extra classes, such as `outdated`. */
  className?: string;
  /** Whether Reply and Resolve show; a thread of drafts only has nothing to answer yet. */
  answerable: boolean;
  /** Shown under the reply box, such as where the reply goes. */
  replyNote?: string;
  /** Explains what Resolve does, when it does not do the obvious. */
  resolveTitle?: string;
}

/** One thread as every tool shows it: folded to a row, or open with its comments, delivery state and reply box. */
export function ThreadCard<TThread extends ExoThread>({
  thread,
  tags,
  location,
  headerEnd,
  foldedEnd,
  className = "",
  answerable,
  replyNote,
  resolveTitle,
}: ThreadCardProps<TThread>) {
  const conversation = useConversation<TThread>();
  const replyKey = replyEditorKey(thread.id);
  const replying = replyKey in conversation.editors;
  const first = thread.comments[0];
  const delivery = deliveryOf(thread);

  if (conversation.isFolded(thread)) {
    const row = (
      <button
        type="button"
        className={foldedEnd ? "thread-folded" : "thread thread-folded"}
        data-thread-id={foldedEnd ? undefined : thread.id}
        onClick={() => conversation.toggleFold(thread.id)}
        title="Show the thread"
        aria-expanded={false}
      >
        <span className="chevron" aria-hidden>
          ▸
        </span>
        {tags}
        {first && <AuthorBadge author={first.author} />}
        <span className="thread-preview">{threadPreview(thread)}</span>
        {thread.resolved && <span className="resolved-tag">Resolved</span>}
      </button>
    );
    // A button cannot hold another, so controls beside the row share a box with it.
    return foldedEnd ? (
      <div className="thread thread-folded-row" data-thread-id={thread.id}>
        {row}
        {foldedEnd}
      </div>
    ) : (
      row
    );
  }

  return (
    <div className={`thread${thread.resolved ? " resolved" : ""}${className ? ` ${className}` : ""}`} data-thread-id={thread.id}>
      <div className="thread-header">
        <button
          type="button"
          className="fold-toggle"
          aria-label="Fold"
          aria-expanded={true}
          title="Fold the thread"
          onClick={() => conversation.toggleFold(thread.id)}
        >
          <span className="chevron open" aria-hidden>
            ▸
          </span>
        </button>
        {tags}
        {location}
        <span className="spacer" />
        {thread.resolved && <span className="resolved-tag">Resolved</span>}
        {headerEnd}
      </div>
      {thread.comments.map((c) => (
        <CommentView key={c.id} comment={c} />
      ))}
      {delivery !== null && (
        <p className={`delivery delivery-${delivery.kind}`} role="status">
          {delivery.text}
        </p>
      )}
      {replying ? (
        <CommentEditor
          editorKey={replyKey}
          label="Reply"
          saveLabel="Save draft reply"
          note={replyNote}
          onSave={(text) => conversation.reply(thread.id, text)}
          onCancel={() => conversation.closeEditor(replyKey)}
        />
      ) : (
        !conversation.readOnly &&
        answerable && (
          <div className="thread-actions">
            <button type="button" className="secondary" title="Write a reply; it is saved as a draft" onClick={() => conversation.openEditor(replyKey)}>
              Reply
            </button>
            <button
              type="button"
              className="secondary"
              title={resolveTitle ?? (thread.resolved ? "Open the thread again" : "Mark the thread as settled; it folds to one line")}
              onClick={() => void conversation.setResolved(thread.id, !thread.resolved)}
            >
              {thread.resolved ? "Reopen" : "Resolve"}
            </button>
          </div>
        )
      )}
    </div>
  );
}

/** The first `length` characters of the thread's first comment on one line, for a folded thread. */
export function threadPreview(thread: ExoThread, length = 80): string {
  const text = (thread.comments[0]?.body ?? "").replace(/\s+/g, " ").trim();
  return text.length <= length ? text : `${text.slice(0, length - 1)}…`;
}
