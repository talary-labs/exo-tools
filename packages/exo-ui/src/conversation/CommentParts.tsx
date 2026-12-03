import { useState, type KeyboardEvent } from "react";
import { RichText } from "../lib/RichText";
import { saveKeyLabel } from "../lib/keys";
import { editEditorKey, useConversation } from "./ConversationContext";
import type { CommentAuthor, ExoComment, ReplyTo } from "./types";

/** How each author kind is named; a kind not listed shows the author's name. */
export const authorLabel: Record<string, string> = {
  developer: "You",
  agent: "Agent",
  "azure-devops": "Azure DevOps",
};

export function AuthorBadge({ author }: { author: CommentAuthor }) {
  const label = authorLabel[author.kind] ?? author.name;
  const showName = author.kind !== "developer" && author.kind !== "agent" && author.name !== "" && author.name !== label;
  return (
    <>
      <span className={`author-badge author-${author.kind}`} title={author.name}>
        {label}
        {showName && <span className="author-name"> · {author.name}</span>}
      </span>
      {author.isBot && (
        <span className="bot-tag" title="Written by a bot or service account">
          Bot
        </span>
      )}
    </>
  );
}

export function CommentBody({ body }: { body: string }) {
  return (
    <div className="comment-body">
      <RichText text={body} />
    </div>
  );
}

interface EditorProps {
  editorKey: string;
  label: string;
  saveLabel: string;
  /** Shown under the text box, such as where the comment goes. */
  note?: string;
  onSave: (text: string) => Promise<boolean>;
  onCancel: () => void;
}

export function CommentEditor({ editorKey, label, saveLabel, note, onSave, onCancel }: EditorProps) {
  const { editors, setEditorText, readOnly } = useConversation();
  const [saving, setSaving] = useState(false);
  const text = editors[editorKey] ?? "";
  const canSave = !readOnly && !saving && text.trim() !== "";

  const save = async () => {
    if (!canSave) return;
    setSaving(true);
    try {
      await onSave(text);
    } finally {
      setSaving(false);
    }
  };

  const onKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === "Enter" && (event.ctrlKey || event.metaKey)) {
      event.preventDefault();
      event.stopPropagation();
      void save();
    } else if (event.key === "Escape") {
      event.preventDefault();
      event.stopPropagation();
      onCancel();
    }
  };

  return (
    <div className="comment-editor">
      <textarea
        aria-label={label}
        placeholder="Write a comment. Markdown is supported."
        value={text}
        disabled={readOnly}
        autoFocus
        rows={3}
        onChange={(e) => setEditorText(editorKey, e.target.value)}
        onKeyDown={onKeyDown}
      />
      {note && <p className="editor-note">{note}</p>}
      <div className="editor-actions">
        <span className="hint">{saveKeyLabel()} to save, Esc to cancel</span>
        <span className="spacer" />
        <button type="button" className="secondary" title="Close the editor without saving" onClick={onCancel}>
          Cancel
        </button>
        <button type="button" className="primary" disabled={!canSave} title="Save it as a draft; Send to agent sends every draft" onClick={() => void save()}>
          {saveLabel}
        </button>
      </div>
    </div>
  );
}

/** One comment with its author and time; a draft can be edited or deleted in place. */
export function CommentView({ comment }: { comment: ExoComment }) {
  const conversation = useConversation();
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const draft = comment.state === "draft";
  const editKey = editEditorKey(comment.id);
  const editing = draft && editKey in conversation.editors;
  const writable = draft && !conversation.readOnly;

  return (
    <div className={`comment${draft ? " draft" : ""}`} data-comment-id={comment.id}>
      <div className="comment-meta">
        <AuthorBadge author={comment.author} />
        {draft && <span className="draft-tag">Draft</span>}
        <time className="comment-time" dateTime={comment.createdAt} title={comment.createdAt}>
          {formatTime(comment.createdAt)}
        </time>
        <span className="spacer" />
        {writable && !editing && !confirmingDelete && (
          <>
            <button type="button" className="link-button" title="Change this draft" onClick={() => conversation.openEditor(editKey, comment.body)}>
              Edit
            </button>
            <button type="button" className="link-button danger" title="Delete this draft; it was never sent" onClick={() => setConfirmingDelete(true)}>
              Delete
            </button>
          </>
        )}
        {writable && confirmingDelete && (
          <span className="confirm-inline" role="group" aria-label="Confirm delete">
            Delete this draft?
            <button
              type="button"
              className="link-button danger"
              title="Delete the draft for good"
              onClick={() => {
                setConfirmingDelete(false);
                void conversation.deleteComment(comment.id);
              }}
            >
              Delete
            </button>
            <button type="button" className="link-button" title="Keep the draft" onClick={() => setConfirmingDelete(false)}>
              Keep
            </button>
          </span>
        )}
      </div>
      {editing ? (
        <CommentEditor
          editorKey={editKey}
          label="Edit draft"
          saveLabel="Save"
          onSave={(text) => conversation.editComment(comment.id, text)}
          onCancel={() => conversation.closeEditor(editKey)}
        />
      ) : (
        <>
          {comment.replyTo && <ReplyToQuote replyTo={comment.replyTo} />}
          <CommentBody body={comment.body} />
        </>
      )}
    </div>
  );
}

function ReplyToQuote({ replyTo }: { replyTo: ReplyTo }) {
  return (
    <blockquote className="reply-to">
      <span className="reply-to-label">{replyTo.source === "agent-note" ? "Reply to agent note" : `Reply to ${replyTo.author}`}</span>
      <CommentBody body={replyTo.body} />
    </blockquote>
  );
}

export function formatTime(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? "" : date.toLocaleString(undefined, { dateStyle: "short", timeStyle: "short" });
}
