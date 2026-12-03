import { CheckIcon, PauseIcon, ThreadButton, XIcon, type ThreadButtonInfo } from "@exo/ui";
import type { Stage, StageState } from "../api/types";
import { pillOf, stateLabel } from "./layout";

interface StageNodeProps {
  stage: Stage;
  selected: boolean;
  threads: ThreadButtonInfo;
  onSelect: () => void;
  onThread: () => void;
}

/**
 * One stage: large when it deploys to an environment, outlined in that environment's blue until it runs; small
 * otherwise. The state shows in the fill and the mark; red is only ever a failure that needs the developer.
 */
export function StageNode({ stage, selected, threads, onSelect, onThread }: StageNodeProps) {
  const pill = pillOf(stage);
  const size = stage.isEnvironment ? "large" : "small";
  const env = stage.isEnvironment && stage.environment ? ` env-${stage.environment}` : "";
  return (
    <div className={`stage anchorable${selected ? " selected" : ""}`} data-stage-key={stage.key}>
      <ThreadButton info={threads} anchorLabel={`stage ${stage.name}`} onClick={onThread} />
      <button
        type="button"
        className={`stage-node ${size} state-${stage.state}${env}`}
        aria-pressed={selected}
        aria-label={`${stage.name}: ${stateLabel[stage.state]}`}
        title={`${stage.name}: ${stateLabel[stage.state]}`}
        onClick={onSelect}
      >
        <StateMark state={stage.state} />
      </button>
      <span className="stage-label">{stage.name}</span>
      {pill && <span className={`stage-pill state-${stage.state}`}>{pill}</span>}
      {stage.classification && <span className="stage-pill classification">{classificationLabel(stage.classification.kind)}</span>}
    </div>
  );
}

/** The mark inside a stage node for its state, shared by the map, the key and the banner. */
export function StateMark({ state }: { state: StageState }) {
  switch (state) {
    case "passed":
      return <CheckIcon />;
    case "failed":
    case "covered":
      return <XIcon />;
    case "waiting":
    case "stuck":
      return <PauseIcon />;
    case "running":
      return <span className="spinner" aria-hidden />;
    default:
      return null;
  }
}

export const classificationLabel = (kind: string) =>
  ({ ourCode: "Our code", flakyTest: "Flaky test", infrastructure: "Infrastructure", externalCheck: "External check" })[kind] ?? kind;
