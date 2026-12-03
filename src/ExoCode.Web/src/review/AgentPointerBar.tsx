import type { AgentPointedEvent } from "../api/types";
import { describePointer, type Pointer } from "../pointers/pointer";

interface AgentPointerBarProps {
  pointed: AgentPointedEvent | null;
  onShow: (pointer: Pointer) => void;
  onOpenExplanation: (explanationId: string) => void;
  onClose: () => void;
}

/** What the agent last pointed at or explained, offered with a button; the page moves only when it is pressed. */
export function AgentPointerBar({ pointed, onShow, onOpenExplanation, onClose }: AgentPointerBarProps) {
  if (pointed === null) return null;

  return (
    <div className="agent-pointer-bar" role="status">
      {pointed.kind === "lines" ? (
        <LinesPointed pointer={{ file: pointed.file, side: pointed.side, startLine: pointed.startLine, endLine: pointed.endLine }} onShow={onShow} />
      ) : (
        <>
          <span>
            Agent explained: <strong>{pointed.title}</strong>
          </span>
          <button
            type="button"
            className="secondary"
            title="Open the explanation in the Conversation tab"
            onClick={() => onOpenExplanation(pointed.explanationId)}
          >
            Open
          </button>
        </>
      )}
      <span className="spacer" />
      <button type="button" className="link-button" aria-label="Close" title="Hide this bar" onClick={onClose}>
        ✕
      </button>
    </div>
  );
}

function LinesPointed({ pointer, onShow }: { pointer: Pointer; onShow: (pointer: Pointer) => void }) {
  return (
    <>
      <span>
        Agent points at <code>{describePointer(pointer)}</code>
      </span>
      <button type="button" className="secondary" title="Open the file at the lines the agent points at" onClick={() => onShow(pointer)}>
        Show
      </button>
    </>
  );
}
