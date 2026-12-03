import { createContext, useContext, type ReactNode } from "react";
import type { ExoThread } from "./types";

/** The editor state and thread actions every tool's threads use; tools may hold more. */
export interface ConversationActions<TThread extends ExoThread = ExoThread> {
  readOnly: boolean;
  /** Text of every open editor by editor key, kept so a refetch or remount does not drop it. */
  editors: Record<string, string>;
  openEditor: (key: string, text?: string) => void;
  setEditorText: (key: string, text: string) => void;
  closeEditor: (key: string) => void;
  /** Whether the thread shows as one row; resolved threads start folded. */
  isFolded: (thread: TThread) => boolean;
  toggleFold: (threadId: string) => void;
  reply: (threadId: string, body: string) => Promise<boolean>;
  editComment: (commentId: string, body: string) => Promise<boolean>;
  deleteComment: (commentId: string) => Promise<boolean>;
  setResolved: (threadId: string, resolved: boolean) => Promise<boolean>;
  /** Takes resolved threads off the Conversation tab's Done list. */
  dismissThreads: (threadIds: string[]) => Promise<boolean>;
}

const Context = createContext<ConversationActions | null>(null);

export function ConversationProvider<TThread extends ExoThread>({
  value,
  children,
}: {
  value: ConversationActions<TThread>;
  children: ReactNode;
}) {
  return <Context.Provider value={value as unknown as ConversationActions}>{children}</Context.Provider>;
}

export function useConversation<TThread extends ExoThread = ExoThread>(): ConversationActions<TThread> {
  const value = useContext(Context);
  if (value === null) throw new Error("useConversation needs a ConversationProvider.");
  return value as unknown as ConversationActions<TThread>;
}

type EditorKind = "new" | "reply" | "edit" | (string & {});

export const editorKey = (kind: EditorKind, id: string) => `${kind}:${id}`;
export const replyEditorKey = (threadId: string) => editorKey("reply", threadId);
export const editEditorKey = (commentId: string) => editorKey("edit", commentId);

export const hasText = (text: string | undefined) => (text ?? "").trim() !== "";
