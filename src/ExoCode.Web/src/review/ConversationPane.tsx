import { useEffect, useMemo, useState } from "react";
import { ConversationSection, ConversationTab } from "@exo/ui";
import type { Explanation, ExplanationStep, Side, Thread } from "../api/types";
import { isAzureDevOps } from "../azureDevOps/azureDevOps";
import { stepEditorKey, useComments } from "../comments/CommentsContext";
import type { Conversation } from "../comments/conversation";
import { CommentEditor, ThreadView } from "../comments/ThreadView";
import { describeLines } from "../comments/threads";
import { RichText } from "../lib/RichText";
import { useBusy } from "../lib/useBusy";
import { AzureDevOpsIcon, LightBulbIcon } from "./icons";

interface ConversationPaneProps {
  conversation: Conversation;
  /** Every thread, for the replies to explanation steps. */
  threads: Thread[];
  /** Newest first. */
  explanations: Explanation[];
  /** The explanation to scroll to, such as the one the pointer bar opened. */
  focusedExplanation: string | null;
  /** Runs once the focused explanation is on screen. */
  onFocused: () => void;
  readOnly: boolean;
  onSend: () => Promise<void>;
  onPickThread: (thread: Thread) => void;
  onPickStep: (step: ExplanationStep) => void;
  onDismiss: (explanationId: string) => Promise<void>;
  showDismissed: boolean;
  onShowDismissedChange: (show: boolean) => void;
}

/** The talk with the agent: its explanations, drafts to send, threads with each side, and threads done. */
export function ConversationPane({
  conversation,
  threads,
  explanations,
  focusedExplanation,
  onFocused,
  readOnly,
  onSend,
  onPickThread,
  onPickStep,
  onDismiss,
  showDismissed,
  onShowDismissedChange,
}: ConversationPaneProps) {
  const threadsById = useMemo(() => new Map(threads.map((thread) => [thread.id, thread])), [threads]);

  // The highlight stays while the pane is open; the focus clears once the card is on screen, which can be after a reload.
  const [highlighted, setHighlighted] = useState<string | null>(null);
  useEffect(() => {
    if (focusedExplanation === null) return;
    const card = document.getElementById(explanationAnchor(focusedExplanation));
    if (card === null) return;
    card.scrollIntoView({ block: "start" });
    setHighlighted(focusedExplanation);
    onFocused();
  }, [focusedExplanation, explanations, onFocused]);

  const [explanationsOpen, setExplanationsOpen] = useState(() => openExplanations.value);
  const toggleExplanations = () =>
    setExplanationsOpen((current) => {
      openExplanations.value = !current;
      return !current;
    });

  return (
    <ConversationTab
      conversation={conversation}
      readOnly={readOnly}
      onSend={onSend}
      emptyText="Nothing here yet. Your comments, and Claude's explanations and replies, show here."
      beforeCount={explanations.length}
      before={(sendButton) =>
        explanations.length > 0 && (
          <ConversationSection
            icon={<LightBulbIcon />}
            title="Explanations"
            count={explanations.length}
            open={explanationsOpen}
            onToggle={toggleExplanations}
            action={sendButton ?? undefined}
          >
            <ul className="item-list" aria-label="Explanations">
              {explanations.map((explanation) => (
                <ExplanationCard
                  key={explanation.id}
                  explanation={explanation}
                  threads={threadsById}
                  focused={explanation.id === highlighted}
                  readOnly={readOnly}
                  onPickStep={onPickStep}
                  onDismiss={onDismiss}
                />
              ))}
            </ul>
          </ConversationSection>
        )
      }
      describe={(thread) => thread.file ?? "the pull request"}
      renderHead={(thread) => (
        <>
          {isAzureDevOps(thread) && (
            <span className="item-source" role="img" aria-label="Azure DevOps" title="Azure DevOps thread">
              <AzureDevOpsIcon />
            </span>
          )}
          <button type="button" className="link-button item-file" title="Open the file at this thread's lines" onClick={() => onPickThread(thread)}>
            {thread.file ?? "Pull request"}
          </button>
          {threadLines(thread) && <span className="hint">{threadLines(thread)}</span>}
        </>
      )}
      renderThread={(thread) => <ThreadView thread={thread} offerDismiss={false} />}
      dismissedCount={conversation.dismissedCount}
      showDismissed={showDismissed}
      onShowDismissedChange={onShowDismissedChange}
    />
  );
}

/** Whether Explanations is open, kept while the page is open. */
const openExplanations = { value: true };

const explanationAnchor = (id: string) => `explanation-${id}`;

interface ExplanationCardProps {
  explanation: Explanation;
  threads: ReadonlyMap<string, Thread>;
  focused: boolean;
  readOnly: boolean;
  onPickStep: (step: ExplanationStep) => void;
  onDismiss: (explanationId: string) => Promise<void>;
}

function ExplanationCard({ explanation, threads, focused, readOnly, onPickStep, onDismiss }: ExplanationCardProps) {
  const [dismissing, run] = useBusy();
  const dismiss = () => run(() => onDismiss(explanation.id));

  return (
    <li className={`explanation-card${focused ? " focused" : ""}`} id={explanationAnchor(explanation.id)} aria-label={explanation.title}>
      <div className="explanation-head">
        <h3>{explanation.title}</h3>
        <span className="spacer" />
        {!readOnly && (
          <button
            type="button"
            className="link-button"
            disabled={dismissing}
            title="Remove this explanation from the Conversation tab"
            onClick={() => void dismiss()}
          >
            Dismiss
          </button>
        )}
      </div>
      <div className="comment-body">
        <RichText text={explanation.summary} />
      </div>
      <ol className="explanation-steps" aria-label={`Steps of ${explanation.title}`}>
        {explanation.steps.map((step) => (
          <ExplanationStepItem
            key={step.index}
            explanationId={explanation.id}
            step={step}
            thread={step.threadId === null ? null : (threads.get(step.threadId) ?? null)}
            onPickStep={onPickStep}
          />
        ))}
      </ol>
    </li>
  );
}

interface ExplanationStepItemProps {
  explanationId: string;
  step: ExplanationStep;
  /** The thread the developer's reply started, once there is one. */
  thread: Thread | null;
  onPickStep: (step: ExplanationStep) => void;
}

/** A step with its code and note, then the developer's reply: its thread once saved, or a Reply button. */
function ExplanationStepItem({ explanationId, step, thread, onPickStep }: ExplanationStepItemProps) {
  const comments = useComments();
  const key = stepEditorKey(explanationId, step.index);
  const replying = key in comments.editors;
  const canReply = !comments.readOnly && !step.changed && step.threadId === null && !replying;

  return (
    <li className="explanation-step">
      <div className="item-location">
        <button type="button" className="link-button item-file" title="Open the file at this step's lines" onClick={() => onPickStep(step)}>
          {step.file}
        </button>
        <span className="hint">{sideLines(step.side, step.startLine, step.endLine)}</span>
        {step.changed && <span className="outdated-tag">Lines changed</span>}
        <span className="spacer" />
        {canReply && (
          <button type="button" className="secondary" title="Write a reply to this step of the explanation" onClick={() => comments.openEditor(key)}>
            Reply
          </button>
        )}
      </div>
      <pre className="anchor-code">{step.code}</pre>
      <div className="comment-body">
        <RichText text={step.note} />
      </div>
      {thread !== null && <ThreadView thread={thread} />}
      {replying && (
        <CommentEditor
          editorKey={key}
          label="Reply to the explanation"
          saveLabel="Save draft reply"
          note="The reply starts a comment thread on these lines."
          onSave={(text) => comments.replyToStep(explanationId, step.index, text)}
          onCancel={() => comments.closeEditor(key)}
        />
      )}
    </li>
  );
}

function threadLines(thread: Thread): string | null {
  const start = thread.startLine ?? thread.anchor?.startLine;
  const end = thread.endLine ?? thread.anchor?.endLine;
  if (start === undefined || start === null || end === undefined || end === null) return null;
  return sideLines(thread.side, start, end);
}

const sideLines = (side: Side | null, start: number, end: number) => `${side === "base" ? "base " : ""}${describeLines(start, end)}`;
