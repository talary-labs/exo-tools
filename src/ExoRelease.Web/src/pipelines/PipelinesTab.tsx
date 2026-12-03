import { AnchoredThreads, CheckIcon, LinkExternalIcon, newThreadEditorKey, ThreadButton, threadButtonInfo, useBusy, useConversation, XIcon } from "@exo/ui";
import { useState, type ReactNode } from "react";
import type { PipelineList, PipelineRow, ReleaseThread, RepoContext } from "../api/types";
import type { ReleaseConversation } from "../conversation/useReleaseConversation";
import { stateLabel } from "../watch/layout";

interface PipelinesTabProps {
  repo: RepoContext;
  pipelines: PipelineList | null;
  threads: readonly ReleaseThread[];
  readOnly: boolean;
  onOpenWatch: (watchId: string) => void;
  onWatchRun: (row: PipelineRow) => Promise<void>;
  onRefresh: () => Promise<void>;
  renderThread: (thread: ReleaseThread) => ReactNode;
}

/** The repo's pipelines, found from the repo and not by name, one row each; rows that need you come first. Watches live on the Change tab. */
export function PipelinesTab({ repo, pipelines, threads, readOnly, onOpenWatch, onWatchRun, onRefresh, renderThread }: PipelinesTabProps) {
  const [filter, setFilter] = useState<"needs-you" | "all">("all");
  const [refreshing, runRefresh] = useBusy();
  const conversation = useConversation<ReleaseThread>() as ReleaseConversation;
  const rows = pipelines?.pipelines ?? [];
  const needsYou = rows.filter((row) => row.level === "needs-you");
  const shown = filter === "needs-you" ? needsYou : rows;
  const itemRef = (row: PipelineRow) => `${repo.id}/${row.definitionId}`;
  const threadsOf = (row: PipelineRow) => threads.filter((t) => t.itemType === "pipeline" && t.itemRef === itemRef(row));

  return (
    <div className="pipelines">
      <div className="pipelines-head">
        <div>
          <h2>Pipelines for {repo.label}</h2>
          <p className="hint">Found from the repo, not by name. Things that need you come first.</p>
        </div>
        <span className="spacer" />
        <span className="segmented" role="group" aria-label="Show">
          <button type="button" aria-pressed={filter === "needs-you"} title="Show only the pipelines that need you" onClick={() => setFilter("needs-you")}>
            Needs you · {needsYou.length}
          </button>
          <button type="button" aria-pressed={filter === "all"} title="Show every pipeline of the repo" onClick={() => setFilter("all")}>
            All · {rows.length}
          </button>
        </span>
        {!readOnly && (
          <button type="button" className="secondary" disabled={refreshing} title="Read the pipelines from Azure DevOps again now" onClick={() => void runRefresh(onRefresh)}>
            Refresh
          </button>
        )}
      </div>
      {pipelines && pipelines.state !== "ok" && <p className="warning">{pipelines.message ?? "Could not read Azure DevOps."}</p>}
      {pipelines === null && <div className="pane-message">Reading the repo's pipelines…</div>}
      <table className="pipeline-table">
        <thead>
          <tr>
            <th>Pipeline</th>
            <th>Latest run</th>
            <th>Stages</th>
            <th>State</th>
            <th aria-label="Action" />
          </tr>
        </thead>
        <tbody>
          {shown.map((row) => (
            <PipelineRowView
              key={row.definitionId}
              row={row}
              threads={threadsOf(row)}
              readOnly={readOnly}
              watchId={row.watchId}
              onOpenWatch={onOpenWatch}
              onWatchRun={onWatchRun}
              onThread={() => {
                const own = threadsOf(row);
                if (own.length === 0) conversation.openEditor(newThreadEditorKey(itemRef(row)));
                else for (const thread of own) if (conversation.isFolded(thread)) conversation.toggleFold(thread.id);
              }}
              extras={
                <AnchoredThreads
                  anchorKey={itemRef(row)}
                  anchorLabel={`${row.name}`}
                  threads={threadsOf(row)}
                  renderThread={renderThread}
                  onCreate={(body) =>
                    conversation.startThread({
                      contextId: repo.id,
                      itemType: "pipeline",
                      itemRef: itemRef(row),
                      anchor: { title: row.name, subtitle: row.buildNumber ? `run ${row.buildNumber} · ${row.statusLine}` : row.statusLine, detail: null },
                      body,
                    })
                  }
                />
              }
            />
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface PipelineRowViewProps {
  row: PipelineRow;
  threads: readonly ReleaseThread[];
  readOnly: boolean;
  watchId: string | null;
  onOpenWatch: (watchId: string) => void;
  onWatchRun: (row: PipelineRow) => Promise<void>;
  onThread: () => void;
  extras: ReactNode;
}

function PipelineRowView({ row, threads, readOnly, watchId, onOpenWatch, onWatchRun, onThread, extras }: PipelineRowViewProps) {
  const [watching, runWatch] = useBusy();
  return (
    <>
      <tr className={`level-${row.level}`}>
        <td className="anchorable pipeline-cell">
          <ThreadButton info={threadButtonInfo(threads)} anchorLabel={`pipeline ${row.name}`} onClick={onThread} />
          <a href={row.url} target="_blank" rel="noreferrer" className="pipeline-name" title="Open the pipeline in Azure DevOps in a new tab">
            {row.name}
          </a>
          <span className="pipeline-kind">
            {row.kind}
            {row.watched && " · watched"}
          </span>
        </td>
        <td>
          {row.runUrl ? (
            <a href={row.runUrl} target="_blank" rel="noreferrer" title="Open this run in Azure DevOps in a new tab">
              {row.buildNumber} <LinkExternalIcon />
            </a>
          ) : (
            <span className="hint">None</span>
          )}
          {row.branch && <div className="hint">{row.branch}</div>}
        </td>
        <td>
          <span className="stage-chips">
            {row.stages.map((stage) => (
              <span
                key={stage.key}
                className={`stage-chip state-${stage.state}${stage.isEnvironment && stage.environment ? ` env-${stage.environment}` : ""}`}
                title={`${stage.name}: ${stateLabel[stage.state]}`}
              >
                {stage.state === "passed" && <CheckIcon />}
                {stage.state === "failed" && <XIcon />}
                {stage.name}
              </span>
            ))}
          </span>
        </td>
        <td className={`row-state level-${row.level}`}>{row.statusLine}</td>
        <td>
          {watchId ? (
            <button type="button" className="secondary" title="Open the release map of the change this pipeline carries" onClick={() => onOpenWatch(watchId)}>
              Open map
            </button>
          ) : (
            row.commit &&
            row.kind !== "PR validation" &&
            !readOnly && (
              <button type="button" className="secondary" disabled={watching} title="Track this run's commit until it is released" onClick={() => void runWatch(() => onWatchRun(row))}>
                Watch
              </button>
            )
          )}
        </td>
      </tr>
      <tr className="pipeline-extras">
        <td colSpan={5}>{extras}</td>
      </tr>
    </>
  );
}
