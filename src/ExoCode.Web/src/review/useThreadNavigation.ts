import { useEffect, useMemo, useRef, useState } from "react";
import type { Thread } from "../api/types";
import { cursorFromView, stepThread, threadOrder, type ThreadCursor } from "../keyboard/threadNavigation";

const threadElement = (id: string) =>
  [...document.querySelectorAll<HTMLElement>(".file-pane [data-thread-id]")].find((el) => el.dataset.threadId === id) ?? null;

interface ThreadNavigationOptions {
  threads: Thread[];
  /** The files in tree order. */
  fileOrder: string[];
  selected: string | null;
  /** The file shown on the files tab, or null when another tab is open. */
  openPath: string | null;
  selectFile: (path: string) => void;
}

/** Steps through the files and threads in tree order, as the `j`, `k`, `n` and `p` keys do. */
export function useThreadNavigation({ threads, fileOrder, selected, openPath, selectFile }: ThreadNavigationOptions) {
  const navigable = useMemo(() => threadOrder(threads, fileOrder), [threads, fileOrder]);
  const lastThread = useRef<{ id: string; top: number } | null>(null);
  const [scrollTarget, setScrollTarget] = useState<string | null>(null);

  // Scrolls to the thread `n` or `p` chose once it is rendered, which can be after its file opens.
  useEffect(() => {
    if (scrollTarget === null) return;
    const reveal = () => {
      const element = threadElement(scrollTarget);
      if (element === null) return false;
      element.scrollIntoView({ block: "center" });
      element.classList.add("thread-focus");
      window.setTimeout(() => element.classList.remove("thread-focus"), 1500);
      lastThread.current = { id: scrollTarget, top: element.getBoundingClientRect().top };
      setScrollTarget(null);
      return true;
    };
    if (reveal()) return;
    const observer = new MutationObserver(() => {
      if (reveal()) observer.disconnect();
    });
    observer.observe(document.body, { childList: true, subtree: true });
    const timer = window.setTimeout(() => observer.disconnect(), 30_000);
    return () => {
      observer.disconnect();
      window.clearTimeout(timer);
    };
  }, [scrollTarget]);

  const threadCursor = (): ThreadCursor => {
    const last = lastThread.current;
    if (last) {
      const index = navigable.findIndex((t) => t.id === last.id);
      const element = threadElement(last.id);
      if (index >= 0 && element && Math.abs(element.getBoundingClientRect().top - last.top) < 4) return { at: index };
    }
    const body = document.querySelector(".file-pane .file-body");
    let firstBelowTop: string | null = null;
    if (body && openPath !== null) {
      const top = body.getBoundingClientRect().top;
      firstBelowTop =
        navigable.find((t) => {
          if (t.file !== openPath) return false;
          const element = threadElement(t.id);
          return element !== null && element.getBoundingClientRect().top >= top - 1;
        })?.id ?? null;
    }
    return cursorFromView(navigable, fileOrder, selected, firstBelowTop);
  };

  const moveThread = (direction: 1 | -1) => {
    const index = stepThread(navigable, threadCursor(), direction);
    if (index === null) return;
    const target = navigable[index]!;
    if (target.file !== openPath) selectFile(target.file!);
    setScrollTarget(target.id);
  };

  const moveFile = (direction: 1 | -1) => {
    if (fileOrder.length === 0) return;
    const current = selected === null ? -1 : fileOrder.indexOf(selected);
    const index = current < 0 ? 0 : Math.min(Math.max(current + direction, 0), fileOrder.length - 1);
    if (fileOrder[index] !== openPath) selectFile(fileOrder[index]!);
  };

  return { moveThread, moveFile };
}
