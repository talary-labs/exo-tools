import { replyEditorKey, editEditorKey, type ConversationActions } from "@exo/ui";
import { useCallback, useMemo, useState } from "react";
import { api, type NewThread } from "../api/client";
import type { ReleaseThread } from "../api/types";

export interface ReleaseConversation extends ConversationActions<ReleaseThread> {
  /** Saves the first comment of a new thread on an anchor as a draft. */
  startThread: (thread: NewThread) => Promise<boolean>;
}

const noEditors: Record<string, string> = {};

/** Editor state and thread actions for the page; every action reads the threads again when it is done. */
export function useReleaseConversation(readOnly: boolean, refresh: () => Promise<void>, onError: (message: string) => void): ReleaseConversation {
  const [editors, setEditors] = useState<Record<string, string>>({});
  // The threads the developer folded or unfolded, away from how they start.
  const [toggled, setToggled] = useState<ReadonlySet<string>>(() => new Set());

  const openEditor = useCallback(
    (key: string, text = "") => {
      if (!readOnly) setEditors((current) => (key in current ? current : { ...current, [key]: text }));
    },
    [readOnly],
  );
  const setEditorText = useCallback((key: string, text: string) => setEditors((current) => ({ ...current, [key]: text })), []);
  const closeEditor = useCallback(
    (key: string) =>
      setEditors((current) => {
        if (!(key in current)) return current;
        const next = { ...current };
        delete next[key];
        return next;
      }),
    [],
  );

  const run = useCallback(
    async (what: string, action: () => Promise<unknown>) => {
      try {
        await action();
        await refresh();
        return true;
      } catch (error) {
        onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
        return false;
      }
    },
    [refresh, onError],
  );

  const isFolded = useCallback((thread: ReleaseThread) => thread.resolved !== toggled.has(thread.id), [toggled]);
  const toggleFold = useCallback(
    (threadId: string) =>
      setToggled((current) => {
        const next = new Set(current);
        if (!next.delete(threadId)) next.add(threadId);
        return next;
      }),
    [],
  );

  const reply = useCallback(
    async (threadId: string, body: string) => {
      const saved = await run("save the reply", () => api.reply(threadId, body));
      if (saved) closeEditor(replyEditorKey(threadId));
      return saved;
    },
    [run, closeEditor],
  );
  const editComment = useCallback(
    async (commentId: string, body: string) => {
      const saved = await run("save the draft", () => api.editComment(commentId, body));
      if (saved) closeEditor(editEditorKey(commentId));
      return saved;
    },
    [run, closeEditor],
  );
  const deleteComment = useCallback((commentId: string) => run("delete the draft", () => api.deleteComment(commentId)), [run]);
  const setResolved = useCallback(
    (threadId: string, resolved: boolean) => run(resolved ? "resolve the thread" : "reopen the thread", () => api.setResolved(threadId, resolved)),
    [run],
  );
  const dismissThreads = useCallback(
    (threadIds: string[]) =>
      run("dismiss the threads", async () => {
        for (const id of threadIds) await api.dismiss(id);
      }),
    [run],
  );
  const startThread = useCallback((thread: NewThread) => run("start the thread", () => api.createThread(thread)), [run]);

  return useMemo(
    () => ({
      readOnly,
      // A closed session shows no editor, so nothing on the page offers a save that cannot happen.
      editors: readOnly ? noEditors : editors,
      openEditor,
      setEditorText,
      closeEditor,
      isFolded,
      toggleFold,
      reply,
      editComment,
      deleteComment,
      setResolved,
      dismissThreads,
      startThread,
    }),
    [readOnly, editors, openEditor, setEditorText, closeEditor, isFolded, toggleFold, reply, editComment, deleteComment, setResolved, dismissThreads, startThread],
  );
}
