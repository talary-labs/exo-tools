import type { ReactNode } from "react";
import { CommentEditor } from "./CommentParts";
import { editorKey, useConversation } from "./ConversationContext";
import type { ExoThread } from "./types";

/** The editor key of a new thread on the anchor with this key. */
export const newThreadEditorKey = (anchorKey: string) => editorKey("new", anchorKey);

interface AnchoredThreadsProps<TThread extends ExoThread> {
  /** Names the anchor uniquely in the tool, such as `stage:4812/Deploy_Prod`. */
  anchorKey: string;
  /** Says what the anchor is, at the top of a new thread. */
  anchorLabel: string;
  threads: readonly TThread[];
  renderThread: (thread: TThread) => ReactNode;
  /** Saves the first comment of a new thread on the anchor as a draft. */
  onCreate: (body: string) => Promise<boolean>;
}

/**
 * What sits directly under an anchor: its threads, open ones expanded, and the editor of a new thread once the thread
 * button opened it. There is no separate thread rail.
 */
export function AnchoredThreads<TThread extends ExoThread>({ anchorKey, anchorLabel, threads, renderThread, onCreate }: AnchoredThreadsProps<TThread>) {
  const conversation = useConversation<TThread>();
  const key = newThreadEditorKey(anchorKey);
  const composing = key in conversation.editors;
  if (threads.length === 0 && !composing) return null;
  return (
    <div className="line-extras anchored-threads">
      {threads.map((thread) => (
        <div key={thread.id}>{renderThread(thread)}</div>
      ))}
      {composing && (
        <div className="thread new-thread">
          <div className="thread-header">
            <span className="thread-location">New thread on {anchorLabel}</span>
          </div>
          <CommentEditor
            editorKey={key}
            label="New comment"
            saveLabel="Save draft"
            onSave={async (text) => {
              const saved = await onCreate(text);
              if (saved) conversation.closeEditor(key);
              return saved;
            }}
            onCancel={() => conversation.closeEditor(key)}
          />
        </div>
      )}
    </div>
  );
}
