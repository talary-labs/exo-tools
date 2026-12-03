import { AnchoredThreads, LinkExternalIcon, newThreadEditorKey, threadButtonInfo, useConversation } from "@exo/ui";
import { Fragment, type ReactNode } from "react";
import type { MapRow, ReleaseThread, Stage, Watch } from "../api/types";
import type { ReleaseConversation } from "../conversation/useReleaseConversation";
import { environmentLabel, environmentsOf, solidInto, stageItemRef, zonesOf, type StageColumn, type Zone } from "./layout";
import { StageDetails } from "./StageDetails";
import { StageNode } from "./StageNode";
import { loadSeen, markSeen, seenAtOf } from "../conversation/seen";

interface ReleaseMapProps {
  watch: Watch;
  contextId: string;
  threads: readonly ReleaseThread[];
  selectedKey: string | null;
  onSelect: (row: MapRow, stage: Stage) => void;
  onShowLog: (stageKey: string) => void;
  onReopen?: (stageKey: string) => Promise<void>;
  renderThread: (thread: ReleaseThread) => ReactNode;
}

/**
 * Every pipeline the change triggered, one row each, with Dev, Staging and Prod in vertical bands so the same
 * environment lines up across pipelines. A stage's threads sit open directly under its row.
 */
export function ReleaseMap({ watch, contextId, threads, selectedKey, onSelect, onShowLog, onReopen, renderThread }: ReleaseMapProps) {
  const conversation = useConversation<ReleaseThread>() as ReleaseConversation;
  const environments = environmentsOf(watch.rows);
  const bands: Zone[] = ["before", ...environments];
  const lanes = watch.rows.filter((row) => !row.later);
  const merged = lanes.some((row) => row.pullRequest);
  const seen = loadSeen();
  const threadsOf = (stage: Stage) => threads.filter((t) => t.itemType === "stage" && t.itemRef === stageItemRef(watch.id, stage));

  if (lanes.length === 0) {
    return <div className="pane-message">No pipeline has picked up this change yet. The map fills in as runs start.</div>;
  }

  return (
    <section className="release-map" aria-label="Release map" style={{ gridTemplateColumns: `minmax(180px, 220px) repeat(${bands.length}, auto)` }}>
      <div className="map-corner" />
      {bands.map((band) => (
        <div key={band} className={`map-band-head band-${band}`}>
          {band === "before" ? "" : environmentLabel(band)}
        </div>
      ))}
      {lanes.map((row) => {
        const rowZones = zonesOf(row.stages);
        const extras = row.stages.filter((stage) => stage.key === selectedKey || threadsOf(stage).length > 0 || newThreadEditorKey(stageItemRef(watch.id, stage)) in conversation.editors);
        let previous: StageColumn | undefined;
        return (
          <Fragment key={row.runId}>
            <div className={`map-row-label${row.later ? " later" : ""}`}>
              <span className="pipeline-kind">{row.kind}</span>
              <strong className="pipeline-name">{row.pipelineName}</strong>
              <a href={row.url} target="_blank" rel="noreferrer" className="run-link" title="Open the run in Azure DevOps">
                run {row.buildNumber} <LinkExternalIcon />
              </a>
              {row.alsoIn.length > 0 && (
                <span className="also-in">
                  Also in{" "}
                  {row.alsoIn.map((later, i) => (
                    <Fragment key={later.runId}>
                      {i > 0 && ", "}
                      <a href={later.url} target="_blank" rel="noreferrer" title={`${later.status}. Open this later run in Azure DevOps in a new tab`}>
                        {later.buildNumber}
                      </a>
                    </Fragment>
                  ))}
                </span>
              )}
            </div>
            {bands.map((band) => (
              <div key={band} className={`map-cell band-${band}${row.later ? " later" : ""}`}>
                {band === "before" && merged && !row.pullRequest && (
                  <span className="merge-in" title="This run started from the merge of the pull request">
                    Merged
                  </span>
                )}
                {rowZones[band].map((column) => {
                  const solid = solidInto(previous, column);
                  const first = previous === undefined && !(band === "before" && merged && !row.pullRequest);
                  previous = column;
                  return (
                    <Fragment key={column.column}>
                      {!first && <span className={`connector${solid ? " solid" : " dashed"}`} aria-hidden />}
                      <div className="stage-column">
                        {column.stages.map((stage) => (
                          <StageNode
                            key={stage.key}
                            stage={stage}
                            selected={stage.key === selectedKey}
                            threads={threadButtonInfo(threadsOf(stage), seenAtOf(threadsOf(stage), seen))}
                            onSelect={() => onSelect(row, stage)}
                            onThread={() => {
                              onSelect(row, stage);
                              const own = threadsOf(stage);
                              markSeen(own);
                              if (own.length === 0) conversation.openEditor(newThreadEditorKey(stageItemRef(watch.id, stage)));
                              else for (const thread of own) if (conversation.isFolded(thread)) conversation.toggleFold(thread.id);
                            }}
                          />
                        ))}
                      </div>
                    </Fragment>
                  );
                })}
                {band === "before" && row.pullRequest && (
                  <>
                    <span className={`connector ${watch.pullRequestStatus === "active" ? "dashed" : "solid"}`} aria-hidden />
                    <span className={`merged-chip${watch.pullRequestStatus === "active" ? " pending" : ""}`}>
                      {watch.pullRequestStatus === "active" ? "Not merged yet" : "Merged"}
                    </span>
                  </>
                )}
              </div>
            ))}
            {extras.length > 0 && (
              <div className="map-row-extras">
                {extras.map((stage) => (
                  <div key={stage.key} className="stage-extras">
                    {stage.key !== selectedKey && <span className="stage-extras-label">{stage.name}</span>}
                    {stage.key === selectedKey && <StageDetails row={row} stage={stage} onShowLog={onShowLog} onReopen={onReopen} />}
                    <AnchoredThreads
                      anchorKey={stageItemRef(watch.id, stage)}
                      anchorLabel={`${stage.name} · ${row.pipelineName} run ${row.buildNumber}`}
                      threads={threadsOf(stage)}
                      renderThread={renderThread}
                      onCreate={(body) =>
                        conversation.startThread({
                          contextId,
                          itemType: "stage",
                          itemRef: stageItemRef(watch.id, stage),
                          anchor: { title: stage.name, subtitle: `${row.pipelineName} · run ${row.buildNumber}`, detail: null },
                          body,
                        })
                      }
                    />
                  </div>
                ))}
              </div>
            )}
          </Fragment>
        );
      })}
    </section>
  );
}
