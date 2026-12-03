import { stepEditorKey, useComments } from "../comments/CommentsContext";
import { CommentBody, CommentEditor } from "../comments/ThreadView";
import { describeLines } from "../comments/threads";
import type { PlacedStep } from "./explanations";

/** An explanation step's note under its lines, with a reply box that starts a thread on them. */
export function StepNote({ placed }: { placed: PlacedStep }) {
  const comments = useComments();
  const { explanationId, title, step } = placed;
  const key = stepEditorKey(explanationId, step.index);
  const replying = key in comments.editors;

  return (
    <section className="thread step-note" aria-label={`Agent explanation: ${title}`}>
      <div className="thread-header">
        <span className="note-badge">Agent</span>
        <span className="step-title">{title}</span>
        <span className="thread-location">{describeLines(step.startLine, step.endLine)}</span>
        {step.changed && <span className="outdated-tag">Lines changed</span>}
      </div>
      <div className="comment">
        <CommentBody body={step.note} />
        {step.changed && (
          <details className="note-code">
            <summary>Code the step was written on</summary>
            <pre className="anchor-code">{step.code}</pre>
          </details>
        )}
      </div>
      {replying ? (
        <CommentEditor
          editorKey={key}
          label="Reply to the explanation"
          saveLabel="Save draft reply"
          note="The reply starts a comment thread on these lines."
          onSave={(text) => comments.replyToStep(explanationId, step.index, text)}
          onCancel={() => comments.closeEditor(key)}
        />
      ) : (
        !comments.readOnly &&
        !step.changed && (
          <div className="thread-actions">
            <button
              type="button"
              className="secondary"
              title="Write a reply to this step of the explanation"
              onClick={() => comments.openEditor(key)}
            >
              Reply
            </button>
          </div>
        )
      )}
    </section>
  );
}
