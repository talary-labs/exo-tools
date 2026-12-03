import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { ConversationProvider, type ConversationActions } from "@exo/ui";
import { api, isReviewClosedError } from "../api/client";
import { foldsByDefault } from "../azureDevOps/azureDevOps";
import type { Thread } from "../api/types";
import type { PlacedStep } from "../explanations/explanations";
import type { LineRange } from "./threads";

export interface PendingComment extends LineRange {
  path: string;
}

type EditorKind = "new" | "reply" | "edit" | "step";

const editorKey = (kind: EditorKind, id: string) => `${kind}:${id}`;

export const newEditorKey = (p: PendingComment) => editorKey("new", `${p.path}:${p.side}:${p.startLine}:${p.endLine}`);
export const replyEditorKey = (threadId: string) => editorKey("reply", threadId);
export const editEditorKey = (commentId: string) => editorKey("edit", commentId);
export const stepEditorKey = (explanationId: string, index: number) => editorKey("step", `${explanationId}:${index}`);

const parseEditorKey = (key: string) => {
  const colon = key.indexOf(":");
  return { kind: key.slice(0, colon) as EditorKind, id: key.slice(colon + 1) };
};

export const hasText = (text: string | undefined) => (text ?? "").trim() !== "";

export interface Comments extends ConversationActions<Thread> {
  readOnly: boolean;
  /** Text of every open editor by editor key, kept here so a refetch or remount does not drop it. */
  editors: Record<string, string>;
  openEditor: (key: string, text?: string) => void;
  setEditorText: (key: string, text: string) => void;
  closeEditor: (key: string) => void;
  /** The new comment started last, while its editor is open. */
  pending: PendingComment | null;
  /** Every new comment whose editor is open, in any file. */
  pendings: PendingComment[];
  startComment: (pending: PendingComment) => void;
  /** Closes the editor of `target`, or of the comment started last. */
  cancelComment: (target?: PendingComment) => void;
  /** Whether the thread shows as one row; resolved and Azure DevOps closed threads start folded. */
  isFolded: (thread: Thread) => boolean;
  toggleFold: (threadId: string) => void;
  createThread: (pending: PendingComment, body: string) => Promise<boolean>;
  /** Starts a draft thread that answers an explanation step, on the step's lines. */
  replyToStep: (explanationId: string, index: number, body: string) => Promise<boolean>;
  reply: (threadId: string, body: string) => Promise<boolean>;
  editComment: (commentId: string, body: string) => Promise<boolean>;
  deleteComment: (commentId: string) => Promise<boolean>;
  setResolved: (threadId: string, resolved: boolean) => Promise<boolean>;
  /** Hides done threads until they get a new comment. */
  dismissThreads: (threadIds: string[]) => Promise<boolean>;
}

const CommentsContext = createContext<Comments | null>(null);

/** Gives the review's comments to its own parts and to the shared thread parts. */
export function CommentsProvider({ value, children }: { value: Comments; children: ReactNode }) {
  return (
    <CommentsContext.Provider value={value}>
      <ConversationProvider value={value}>{children}</ConversationProvider>
    </CommentsContext.Provider>
  );
}

export function useComments(): Comments {
  const value = useContext(CommentsContext);
  if (value === null) throw new Error("useComments needs a CommentsProvider.");
  return value;
}

interface CommentsStateOptions {
  reviewId: string;
  readOnly: boolean;
  /** Refetches the threads after a change. */
  refresh: () => Promise<void>;
  /** Refetches the explanations after a reply to a step. */
  refreshExplanations?: () => Promise<void>;
  onError: (message: string) => void;
  onClosed: () => void;
}

interface Unsaved {
  editors: Record<string, string>;
  pendings: PendingComment[];
}

const unsavedKey = (reviewId: string) => `exocode.unsaved.${reviewId}`;

function loadUnsaved(reviewId: string): Unsaved {
  try {
    const saved = JSON.parse(window.sessionStorage.getItem(unsavedKey(reviewId)) ?? "null") as Unsaved | null;
    if (saved?.editors && Array.isArray(saved.pendings)) return saved;
  } catch {
    // Storage that is blocked or holds something else starts the page with no unsaved text.
  }
  return { editors: {}, pendings: [] };
}

function saveUnsaved(reviewId: string, editors: Record<string, string>, pendings: PendingComment[]) {
  const kept: Unsaved = {
    editors: Object.fromEntries(Object.entries(editors).filter(([, text]) => hasText(text))),
    pendings: pendings.filter((p) => hasText(editors[newEditorKey(p)])),
  };
  try {
    if (Object.keys(kept.editors).length === 0) window.sessionStorage.removeItem(unsavedKey(reviewId));
    else window.sessionStorage.setItem(unsavedKey(reviewId), JSON.stringify(kept));
  } catch {
    // Without storage the text still lasts until the page reloads.
  }
}

/** The files that hold an open editor with text in it. */
export function unsavedFiles(
  comments: Pick<Comments, "editors" | "pendings">,
  threads: readonly Thread[],
  steps: readonly PlacedStep[],
): Set<string> {
  const files = new Set<string>();
  for (const p of comments.pendings) if (hasText(comments.editors[newEditorKey(p)])) files.add(p.path);
  for (const [key, text] of Object.entries(comments.editors)) {
    if (!hasText(text)) continue;
    const file = fileOfEditor(key, threads, steps);
    if (file) files.add(file);
  }
  return files;
}

/** The file a reply, edit or step editor writes on; new comments carry their own path. */
function fileOfEditor(key: string, threads: readonly Thread[], steps: readonly PlacedStep[]): string | null | undefined {
  const { kind, id } = parseEditorKey(key);
  switch (kind) {
    case "reply":
      return threads.find((t) => t.id === id)?.file;
    case "edit":
      return threads.find((t) => t.comments.some((c) => c.id === id))?.file;
    case "step":
      return steps.find((s) => stepEditorKey(s.explanationId, s.step.index) === key)?.step.file;
    case "new":
      return null;
  }
}

/** Editor state and thread actions for the review page; open editors outlast navigation and reloads of the tab. */
export function useCommentsState({ reviewId, readOnly, refresh, refreshExplanations, onError, onClosed }: CommentsStateOptions): Comments {
  const [initial] = useState(() => loadUnsaved(reviewId));
  const [editors, setEditors] = useState<Record<string, string>>(initial.editors);
  const [pendings, setPendings] = useState<PendingComment[]>(initial.pendings);
  const [activeKey, setActiveKey] = useState<string | null>(null);
  // The threads the developer folded or unfolded, away from how they start.
  const [toggled, setToggled] = useState<ReadonlySet<string>>(() => new Set());
  const pending = pendings.find((p) => newEditorKey(p) === activeKey) ?? null;
  const pendingRef = useRef(pending);
  pendingRef.current = pending;
  const editorsRef = useRef(editors);
  editorsRef.current = editors;
  const pendingsRef = useRef(pendings);
  pendingsRef.current = pendings;

  useEffect(() => saveUnsaved(reviewId, editors, pendings), [reviewId, editors, pendings]);

  const openEditor = useCallback((key: string, text = "") => {
    setEditors((current) => (key in current ? current : { ...current, [key]: text }));
  }, []);
  const setEditorText = useCallback((key: string, text: string) => setEditors((current) => ({ ...current, [key]: text })), []);
  const closeEditor = useCallback((key: string) => {
    setEditors((current) => {
      if (!(key in current)) return current;
      const next = { ...current };
      delete next[key];
      return next;
    });
  }, []);

  const dropPending = useCallback(
    (target: PendingComment) => {
      const key = newEditorKey(target);
      closeEditor(key);
      setPendings((current) => current.filter((p) => newEditorKey(p) !== key));
      setActiveKey((current) => (current === key ? null : current));
    },
    [closeEditor],
  );

  // A new comment with no text yet gives way to the next one, as the developer moved on from it.
  const startComment = useCallback(
    (next: PendingComment) => {
      const key = newEditorKey(next);
      const blank = pendingsRef.current.map(newEditorKey).filter((k) => k !== key && !hasText(editorsRef.current[k]));
      for (const k of blank) closeEditor(k);
      const dropped = new Set([...blank, key]);
      setPendings((current) => [...current.filter((p) => !dropped.has(newEditorKey(p))), next]);
      openEditor(key);
      setActiveKey(key);
    },
    [openEditor, closeEditor],
  );
  const cancelComment = useCallback(
    (target?: PendingComment) => {
      const shown = target ?? pendingRef.current;
      if (shown) dropPending(shown);
    },
    [dropPending],
  );

  const isFolded = useCallback((thread: Thread) => foldsByDefault(thread) !== toggled.has(thread.id), [toggled]);

  const toggleFold = useCallback((threadId: string) => {
    setToggled((current) => {
      const next = new Set(current);
      if (!next.delete(threadId)) next.add(threadId);
      return next;
    });
  }, []);

  const run = useCallback(
    async (what: string, action: () => Promise<unknown>): Promise<boolean> => {
      try {
        await action();
        await refresh();
        return true;
      } catch (error) {
        if (isReviewClosedError(error)) onClosed();
        else onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
        return false;
      }
    },
    [refresh, onError, onClosed],
  );

  const createThread = useCallback(
    async (target: PendingComment, body: string) => {
      const saved = await run("save the comment", () =>
        api.createThread(reviewId, {
          file: target.path,
          side: target.side,
          startLine: target.startLine,
          endLine: target.endLine,
          body,
        }),
      );
      if (saved) dropPending(target);
      return saved;
    },
    [reviewId, run, dropPending],
  );

  const replyToStep = useCallback(
    async (explanationId: string, index: number, body: string) => {
      const saved = await run("save the reply", async () => {
        await api.replyToStep(reviewId, explanationId, index, body);
        await refreshExplanations?.();
      });
      if (saved) closeEditor(stepEditorKey(explanationId, index));
      return saved;
    },
    [reviewId, run, closeEditor, refreshExplanations],
  );

  const reply = useCallback(
    async (threadId: string, body: string) => {
      const saved = await run("save the reply", () => api.reply(reviewId, threadId, body));
      if (saved) closeEditor(replyEditorKey(threadId));
      return saved;
    },
    [reviewId, run, closeEditor],
  );

  const editComment = useCallback(
    async (commentId: string, body: string) => {
      const saved = await run("save the draft", () => api.editComment(reviewId, commentId, body));
      if (saved) closeEditor(editEditorKey(commentId));
      return saved;
    },
    [reviewId, run, closeEditor],
  );

  const deleteComment = useCallback(
    (commentId: string) => run("delete the draft", () => api.deleteComment(reviewId, commentId)),
    [reviewId, run],
  );

  const setResolved = useCallback(
    async (threadId: string, resolved: boolean) => {
      const saved = await run(resolved ? "resolve the thread" : "reopen the thread", () =>
        api.setResolved(reviewId, threadId, resolved),
      );
      if (saved) {
        setToggled((current) => {
          if (!current.has(threadId)) return current;
          const next = new Set(current);
          next.delete(threadId);
          return next;
        });
      }
      return saved;
    },
    [reviewId, run],
  );

  const dismissThreads = useCallback(
    (threadIds: string[]) =>
      run(threadIds.length === 1 ? "dismiss the thread" : "dismiss the threads", async () => {
        for (const threadId of threadIds) await api.dismissThread(reviewId, threadId);
      }),
    [reviewId, run],
  );

  return useMemo(
    () => ({
      readOnly,
      editors,
      openEditor,
      setEditorText,
      closeEditor,
      pending,
      pendings,
      startComment,
      cancelComment,
      isFolded,
      toggleFold,
      createThread,
      replyToStep,
      reply,
      editComment,
      deleteComment,
      setResolved,
      dismissThreads,
    }),
    [
      readOnly,
      editors,
      openEditor,
      setEditorText,
      closeEditor,
      pending,
      pendings,
      startComment,
      cancelComment,
      isFolded,
      toggleFold,
      createThread,
      replyToStep,
      reply,
      editComment,
      deleteComment,
      setResolved,
      dismissThreads,
    ],
  );
}

/** The threads a line shows, and the new comments and explanation steps that end on it. */
export interface LineData {
  threads: Thread[];
  newComments: PendingComment[];
  steps: PlacedStep[];
}
