import { AnchoredThreads, Dialog, HelpIcon, newThreadEditorKey, threadButtonInfo, useBusy, useConversation } from "@exo/ui";
import { useState, type ReactNode } from "react";
import { api } from "../api/client";
import type { Environment, MapRow, ReleaseThread, Stage, StageState, StatusBanner, Watch } from "../api/types";
import type { ReleaseConversation } from "../conversation/useReleaseConversation";
import { FollowUps } from "./FollowUps";
import { LogDialog } from "./LogDialog";
import { environmentLabel } from "./layout";
import { ReleaseMap } from "./ReleaseMap";
import { StateMark } from "./StageNode";
import { StatusBannerView } from "./StatusBannerView";

interface WatchPageProps {
  watch: Watch;
  contextId: string;
  threads: readonly ReleaseThread[];
  readOnly: boolean;
  onChanged: () => Promise<void>;
  onError: (message: string) => void;
  renderThread: (thread: ReleaseThread) => ReactNode;
}

/** One watched change: the banner, the red strips, the release map and the follow-ups. */
export function WatchPage({ watch, contextId, threads, readOnly, onChanged, onError, renderThread }: WatchPageProps) {
  const conversation = useConversation<ReleaseThread>() as ReleaseConversation;
  const [selected, setSelected] = useState<string | null>(null);
  const [logOf, setLogOf] = useState<string | null>(null);
  const [showKey, setShowKey] = useState(false);
  const [stopping, runStop] = useBusy();
  const watchThreads = threads.filter((t) => t.itemType === "watch" && t.itemRef === watch.id);

  /** Runs an action, telling the developer what failed instead of failing silently. */
  const attempt = async (what: string, action: () => Promise<void>) => {
    try {
      await action();
    } catch (error) {
      onError(`Could not ${what}. ${error instanceof Error ? error.message : String(error)}`);
    }
  };

  const select = (row: MapRow, stage: Stage) => {
    setSelected(stage.key);
    void api
      .select({
        contextId,
        itemType: "stage",
        itemRef: `${watch.id}/${stage.key}`,
        anchor: { title: stage.name, subtitle: `${row.pipelineName} · run ${row.buildNumber}`, detail: `State: ${stage.state}` },
      })
      .catch(() => undefined);
  };

  const onAction = (banner: StatusBanner) => {
    if (banner.action?.kind === "link" && banner.action.url) window.open(banner.action.url, "_blank", "noreferrer");
    else if (banner.action?.kind === "log" && banner.action.stageKey) setLogOf(banner.action.stageKey);
    else document.getElementById("follow-ups")?.scrollIntoView({ block: "start" });
  };

  return (
    <div className="watch-page">
      <div className="watch-nav">
        <span className="spacer" />
        {!readOnly && !watch.stopped && (
          <button
            type="button"
            className="secondary"
            title="Stop following this change; the agent is no longer told about it"
            disabled={stopping}
            onClick={() => void runStop(() => attempt("stop watching", async () => {
              await api.stopWatch(watch.id);
              await onChanged();
            }))}
          >
            Stop watching
          </button>
        )}
        {watch.stopped && <span className="hint">No longer watched</span>}
      </div>
      <StatusBannerView
        watch={watch}
        threads={threadButtonInfo(watchThreads)}
        onThread={() => {
          if (watchThreads.length === 0) conversation.openEditor(newThreadEditorKey(watch.id));
        }}
        onAction={onAction}
        onStrip={(strip) => setLogOf(strip.stageKey)}
      />
      <AnchoredThreads
        anchorKey={watch.id}
        anchorLabel={`the change ${watch.title}`}
        threads={watchThreads}
        renderThread={renderThread}
        onCreate={(body) =>
          conversation.startThread({
            contextId,
            itemType: "watch",
            itemRef: watch.id,
            anchor: { title: watch.title, subtitle: `${watch.commit ? watch.commit.slice(0, 7) : `PR ${watch.pullRequestId}`} · ${watch.banner.text}`, detail: null },
            body,
          })
        }
      />
      <div className="map-head">
        <h2>Release map</h2>
        <span className="hint">Select a stage to talk about it. Its log can go to the agent as context.</span>
        <span className="spacer" />
        <button type="button" className="secondary" title="Show what each icon and line on the map means" onClick={() => setShowKey(true)}>
          <HelpIcon />
          Key
        </button>
      </div>
      <ReleaseMap
        watch={watch}
        contextId={contextId}
        threads={threads}
        selectedKey={selected}
        onSelect={select}
        onShowLog={setLogOf}
        onReopen={readOnly ? undefined : (stageKey) =>
          attempt("reopen the failure", async () => {
            await api.reopenCovered(watch.id, stageKey);
            await onChanged();
          })
        }
        renderThread={renderThread}
      />
      <FollowUps watch={watch} readOnly={readOnly} onChanged={onChanged} onError={onError} />
      {showKey && <MapKey onClose={() => setShowKey(false)} />}
      {logOf && <LogDialog repoId={watch.repoId} stageKey={logOf} onClose={() => setLogOf(null)} />}
    </div>
  );
}

const keyStates: [StageState, string, string][] = [
  ["passed", "Passed", "The stage finished with success."],
  ["failed", "Failed", "The stage failed and needs you."],
  ["covered", "Failed, covered by a later run", "A later run with your change passed the same stage. Worth a look, nothing to do."],
  ["running", "Running", "The stage is running now."],
  ["waiting", "Waiting or stuck", "Waiting for someone to approve, or running much longer than usual."],
  ["notStarted", "Not started", "The stage has not started yet, or the run ended without it."],
];

const keyEnvironments: Environment[] = ["dev", "stg", "prd"];

/** What each icon and line on the map means, each beside the icon the map uses. */
function MapKey({ onClose }: { onClose: () => void }) {
  return (
    <Dialog title="Map key" onClose={onClose}>
      <ul className="map-key">
        {keyStates.map(([state, label, meaning]) => (
          <li key={state}>
            <span className="map-key-icon">
              <span className={`stage-node small state-${state}`} aria-hidden>
                <StateMark state={state} />
              </span>
            </span>
            <span className="map-key-meaning">
              <strong>{label}</strong>
              <span className="hint">{meaning}</span>
            </span>
          </li>
        ))}
        {keyEnvironments.map((environment) => (
          <li key={environment}>
            <span className="map-key-icon">
              <span className={`stage-node large state-notStarted env-${environment}`} aria-hidden />
            </span>
            <span className="map-key-meaning">
              <strong>Deploys to {environmentLabel(environment)}</strong>
              <span className="hint">A large stage deploys to an environment. Before it runs, its outline is the environment's blue.</span>
            </span>
          </li>
        ))}
        <li>
          <span className="map-key-icon">
            <span className="connector solid map-key-line" aria-hidden />
          </span>
          <span className="map-key-meaning">
            <strong>Ran</strong>
            <span className="hint">The stages on both sides have run.</span>
          </span>
        </li>
        <li>
          <span className="map-key-icon">
            <span className="connector dashed map-key-line" aria-hidden />
          </span>
          <span className="map-key-meaning">
            <strong>Not run yet</strong>
            <span className="hint">The stage after it has not run yet.</span>
          </span>
        </li>
      </ul>
    </Dialog>
  );
}
