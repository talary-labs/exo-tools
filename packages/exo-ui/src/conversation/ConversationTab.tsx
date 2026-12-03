import { useId, useState, type ReactNode } from "react";
import { AgentIcon, CheckCircleIcon, ChevronDownIcon, PencilIcon, PersonIcon } from "../icons/icons";
import { useBusy } from "../lib/useBusy";
import type { Conversation, ConversationItem } from "./conversation";
import { useConversation } from "./ConversationContext";
import type { ExoContext, ExoThread } from "./types";

interface ConversationTabProps<TThread extends ExoThread> {
  conversation: Conversation<TThread>;
  readOnly: boolean;
  onSend: () => Promise<void>;
  /** What the thread's link above it shows: a snapshot of its anchor, so the thread reads on its own. */
  renderHead: (thread: TThread) => ReactNode;
  /** The thread itself, as the tool shows it under its anchor. */
  renderThread: (thread: TThread) => ReactNode;
  /** Names the thread for the Dismiss button's label, such as its file. */
  describe?: (thread: TThread) => string;
  /** Sections a tool shows first, such as the agent's explanations; given the Send button for its heading. */
  before?: (sendButton: ReactNode) => ReactNode;
  /** How many items `before` shows, so an empty tab says so. */
  beforeCount?: number;
  /** Every context of the session; with more than one, the tab offers a filter and tags each thread. */
  contexts?: readonly ExoContext[];
  emptyText?: string;
  /** Done threads the developer dismissed; above zero, with `onShowDismissedChange`, the tab offers to show them. */
  dismissedCount?: number;
  showDismissed?: boolean;
  onShowDismissedChange?: (show: boolean) => void;
}

/** The one list of every thread: drafts to send, threads with each side, and threads done. */
export function ConversationTab<TThread extends ExoThread>({
  conversation,
  readOnly,
  onSend,
  renderHead,
  renderThread,
  describe,
  before,
  beforeCount = 0,
  contexts = [],
  emptyText = "Nothing here yet. Your comments, and Claude's replies, show here.",
  dismissedCount = 0,
  showDismissed = false,
  onShowDismissedChange,
}: ConversationTabProps<TThread>) {
  const [sending, runSend] = useBusy();
  const [dismissingDone, runDismissDone] = useBusy();
  const actions = useConversation<TThread>();
  const [contextId, setContextId] = useState<string>("all");
  const [open, setOpen] = useState(() => ({ ...openSections }));
  const toggle = (key: SectionKey) =>
    setOpen((current) => {
      const next = { ...current, [key]: !current[key] };
      openSections[key] = next[key];
      return next;
    });

  const inContext = (items: ConversationItem<TThread>[]) =>
    contextId === "all" ? items : items.filter(({ thread }) => thread.contextId === contextId);
  const drafts = inContext(conversation.drafts);
  const sent = inContext(conversation.sent);
  const waiting = inContext(conversation.waiting);
  const done = inContext(conversation.done);
  const undismissed = done.filter(({ thread }) => !thread.dismissed);
  const offersShowDismissed = onShowDismissedChange !== undefined && (dismissedCount > 0 || showDismissed);
  const contextLabel = new Map(contexts.map((context) => [context.id, context.label]));

  // Send sends every draft of the session, so it counts them all whatever the filter shows.
  const allDrafts = conversation.drafts.length;
  const sendButton = (
    <button
      type="button"
      className="primary"
      disabled={readOnly || sending || allDrafts === 0}
      title="Send every draft to the agent in one batch"
      onClick={() => void runSend(onSend)}
    >
      Send to agent ({allDrafts})
    </button>
  );
  const anything = beforeCount + drafts.length + sent.length + waiting.length + done.length > 0;
  const items = (label: string, list: ConversationItem<TThread>[], dismissible = false) => (
    <ul className="item-list" aria-label={label}>
      {list.map(({ thread, comment }) => (
        <ThreadItem
          key={`${thread.id}:${comment.id}`}
          thread={thread}
          head={renderHead(thread)}
          body={renderThread(thread)}
          contextLabel={contexts.length > 1 && thread.contextId ? contextLabel.get(thread.contextId) : undefined}
          dismissLabel={describe ? `Dismiss the thread on ${describe(thread)}` : "Dismiss the thread"}
          dismissible={dismissible && !actions.readOnly}
        />
      ))}
    </ul>
  );

  return (
    <div className="conversation">
      {(contexts.length > 1 || offersShowDismissed) && (
        <div className="conversation-filter">
          {offersShowDismissed && (
            <label title="Show the done threads you dismissed, here and where they were written">
              <input type="checkbox" checked={showDismissed} onChange={(e) => onShowDismissedChange?.(e.target.checked)} />
              Show dismissed ({dismissedCount})
            </label>
          )}
          {contexts.length > 1 && (
            <label>
              Show
              <select value={contextId} onChange={(e) => setContextId(e.target.value)} aria-label="Context" title="Show the threads of one piece of work, or of all">
                <option value="all">Every {contexts[0]?.kind ?? "context"}</option>
                {contexts.map((context) => (
                  <option key={context.id} value={context.id}>
                    {context.label}
                  </option>
                ))}
              </select>
            </label>
          )}
        </div>
      )}
      {!anything && <div className="pane-message">{emptyText}</div>}
      {before?.(allDrafts > 0 ? sendButton : null)}
      {(drafts.length > 0 || sent.length > 0) && (
        <div className="conversation-pair">
          {drafts.length > 0 && (
            <ConversationSection icon={<PencilIcon />} title="Drafts" count={drafts.length} open={open.pair} onToggle={() => toggle("pair")} action={sendButton}>
              {items("Drafts", drafts)}
            </ConversationSection>
          )}
          {sent.length > 0 && (
            <ConversationSection icon={<AgentIcon />} title="With the agent" count={sent.length} open={open.pair} onToggle={() => toggle("pair")}>
              {items("With the agent", sent)}
            </ConversationSection>
          )}
        </div>
      )}
      {waiting.length > 0 && (
        <ConversationSection icon={<PersonIcon />} title="Waiting for you" count={waiting.length} open={open.waiting} onToggle={() => toggle("waiting")}>
          {items("Waiting for you", waiting)}
        </ConversationSection>
      )}
      {done.length > 0 && (
        <ConversationSection
          icon={<CheckCircleIcon />}
          title="Done"
          count={done.length}
          open={open.done}
          onToggle={() => toggle("done")}
          action={
            !readOnly &&
            undismissed.length > 0 && (
              <button
                type="button"
                className="link-button"
                disabled={dismissingDone}
                title="Hide every done thread until it gets a new comment"
                onClick={() => void runDismissDone(async () => void (await actions.dismissThreads(undismissed.map(({ thread }) => thread.id))))}
              >
                Dismiss all
              </button>
            )
          }
        >
          {items("Done", done, true)}
        </ConversationSection>
      )}
    </div>
  );
}

/** Drafts and With the agent open and close together, as one pair. */
type SectionKey = "pair" | "waiting" | "done";

/** Which sections are open, kept while the page is open. */
const openSections: Record<SectionKey, boolean> = { pair: true, waiting: true, done: true };

interface SectionProps {
  icon: ReactNode;
  title: string;
  count: number;
  open: boolean;
  onToggle: () => void;
  /** A control on the right of the heading, such as Send to agent. */
  action?: ReactNode;
  children: ReactNode;
}

/** A section of a tab that folds under its heading, with a count and an optional control. */
export function ConversationSection({ icon, title, count, open, onToggle, action, children }: SectionProps) {
  const bodyId = useId();
  return (
    <section className={`tab-section conversation-section${open ? "" : " collapsed"}`} aria-label={title}>
      <div className="tab-section-head">
        <h2>
          <button
            type="button"
            className="section-toggle"
            aria-expanded={open}
            aria-controls={bodyId}
            title={open ? `Close ${title}` : `Open ${title}`}
            onClick={onToggle}
          >
            <ChevronDownIcon />
            {icon}
            {title}
            <span className="tab-count">{count}</span>
          </button>
        </h2>
        <span className="spacer" />
        {action}
      </div>
      <div id={bodyId} hidden={!open}>
        {children}
      </div>
    </section>
  );
}

interface ThreadItemProps<TThread extends ExoThread> {
  thread: TThread;
  head: ReactNode;
  body: ReactNode;
  contextLabel: string | undefined;
  dismissLabel: string;
  dismissible: boolean;
}

function ThreadItem<TThread extends ExoThread>({ thread, head, body, contextLabel, dismissLabel, dismissible }: ThreadItemProps<TThread>) {
  const actions = useConversation<TThread>();
  const [dismissing, run] = useBusy();
  return (
    <li className="item">
      <div className="item-location">
        {contextLabel && <span className="context-tag">{contextLabel}</span>}
        {head}
        {thread.dismissed ? (
          <>
            <span className="spacer" />
            <span className="hint">Dismissed</span>
          </>
        ) : dismissible && (
          <>
            <span className="spacer" />
            <button
              type="button"
              className="link-button"
              disabled={dismissing}
              aria-label={dismissLabel}
              title="Hide this thread until it gets a new comment"
              onClick={() => void run(async () => void (await actions.dismissThreads([thread.id])))}
            >
              Dismiss
            </button>
          </>
        )}
      </div>
      {body}
    </li>
  );
}
