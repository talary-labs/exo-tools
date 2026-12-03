import { LinkExternalIcon, useBusy } from "@exo/ui";
import type { MapRow, Stage } from "../api/types";
import { duration, environmentLabel, minutesSince, stateLabel } from "./layout";
import { classificationLabel } from "./StageNode";

interface StageDetailsProps {
  row: MapRow;
  stage: Stage;
  onShowLog: (stageKey: string) => void;
  /** Left out when the session is closed, so the failure cannot be reopened. */
  onReopen?: (stageKey: string) => Promise<void>;
}

/** The facts of the selected stage, under its row: state, times, who can approve, and what covered a failure. */
export function StageDetails({ row, stage, onShowLog, onReopen }: StageDetailsProps) {
  const [reopening, runReopen] = useBusy();
  const waited = minutesSince(stage.waitingSince);
  const ranFor =
    stage.startedAt && stage.finishedAt ? Math.max(1, Math.round((Date.parse(stage.finishedAt) - Date.parse(stage.startedAt)) / 60_000)) : null;
  return (
    <div className={`stage-details state-${stage.state}`} aria-label={`Details of ${stage.name}`}>
      <div className="stage-details-head">
        <h3>{stage.name}</h3>
        <span className="hint">
          {row.pipelineName} · run {row.buildNumber}
          {stage.environment && ` · ${environmentLabel(stage.environment)}`}
        </span>
      </div>
      <dl className="facts">
        <div>
          <dt>State</dt>
          <dd>{stateLabel[stage.state]}</dd>
        </div>
        {waited !== null && (
          <div>
            <dt>Waiting</dt>
            <dd>{duration(waited)}</dd>
          </div>
        )}
        {ranFor !== null && (
          <div>
            <dt>Took</dt>
            <dd>{duration(ranFor)}</dd>
          </div>
        )}
        {stage.usualMinutes !== null && (
          <div>
            <dt>Usually</dt>
            <dd>about {duration(stage.usualMinutes)}</dd>
          </div>
        )}
        {stage.approvers.length > 0 && (
          <div>
            <dt>Approvers</dt>
            <dd>{stage.approvers.join(", ")}</dd>
          </div>
        )}
        {stage.coveredBy && (
          <div>
            <dt>Covered by</dt>
            <dd>
              <a href={stage.coveredBy.url} target="_blank" rel="noreferrer" title="Open the covering run in Azure DevOps in a new tab">
                run {stage.coveredBy.buildNumber}
              </a>{" "}
              for commit <code>{stage.coveredBy.commit.slice(0, 7)}</code>, which contains your change
            </dd>
          </div>
        )}
        {stage.classification && (
          <div>
            <dt>Failure type</dt>
            <dd>
              {classificationLabel(stage.classification.kind)}: {stage.classification.note}
            </dd>
          </div>
        )}
        {stage.reopened && (
          <div>
            <dt>Cover</dt>
            <dd>You reopened this failure, so it counts as not covered.</dd>
          </div>
        )}
      </dl>
      <div className="stage-details-actions">
        {(stage.state === "failed" || stage.state === "covered" || stage.state === "running" || stage.state === "stuck") && (
          <button type="button" className="secondary" title="Show the stage's log here; it can go to the agent as context" onClick={() => onShowLog(stage.key)}>
            Show {stage.state === "failed" || stage.state === "covered" ? "failed " : ""}log
          </button>
        )}
        {stage.state === "covered" && onReopen && (
          <button type="button" className="secondary" disabled={reopening} title="Count this failure as not covered; the agent is told" onClick={() => void runReopen(() => onReopen(stage.key))}>
            Not covered, reopen
          </button>
        )}
        <a className="link-button" href={row.url} target="_blank" rel="noreferrer" title="Open the run in Azure DevOps in a new tab">
          Open in Azure DevOps <LinkExternalIcon />
        </a>
      </div>
    </div>
  );
}
