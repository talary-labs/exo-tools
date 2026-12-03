import { AnchoredThreads, newThreadEditorKey, ThreadButton, threadButtonInfo, useConversation } from "@exo/ui";
import type { ReactNode } from "react";
import type { AnchorSnapshot, InsightsThread } from "../api/types";
import type { InsightsConversation } from "../conversation/useInsightsConversation";

interface AnchoredProps {
  contextId: string;
  itemType: string;
  itemRef: string;
  anchor: AnchorSnapshot;
  /** What the object is, for the thread button's label, such as "finding The callback came late". */
  label: string;
  threads: readonly InsightsThread[];
  renderThread: (thread: InsightsThread) => ReactNode;
  className?: string;
  /** Tells the agent the engineer pointed at the object, so "this" in the chat means it. */
  onPoint?: () => void;
  children: ReactNode;
}

/** Threads anchored to an object of this page. */
export function threadsOf(threads: readonly InsightsThread[], itemType: string, itemRef: string): InsightsThread[] {
  return threads.filter((t) => t.itemType === itemType && t.itemRef === itemRef);
}

/**
 * An object the engineer can talk about: the thread button at its top left, and its threads open directly under it.
 * Every finding, evidence card, case and chart range on the page is one.
 */
export function Anchored({ contextId, itemType, itemRef, anchor, label, threads, renderThread, className = "", onPoint, children }: AnchoredProps) {
  const conversation = useConversation<InsightsThread>() as InsightsConversation;
  const mine = threadsOf(threads, itemType, itemRef);
  const key = `${itemType}:${itemRef}`;
  return (
    <div className={`anchored ${className}`} onClick={onPoint}>
      <div className="anchored-head">
        <ThreadButton
          info={threadButtonInfo(mine)}
          anchorLabel={label}
          onClick={() => {
            if (mine.length === 0) conversation.openEditor(newThreadEditorKey(key));
            else conversation.toggleFold(mine[0]!.id);
          }}
        />
        <div className="anchored-body">{children}</div>
      </div>
      <AnchoredThreads
        anchorKey={key}
        anchorLabel={label}
        threads={mine}
        renderThread={renderThread}
        onCreate={(body) => conversation.startThread({ contextId, itemType, itemRef, anchor, body })}
      />
    </div>
  );
}
