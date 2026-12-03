import { useBusy } from "@exo/ui";
import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import { api } from "../api/client";
import type { EarlierSession, RepoContext, Watch, WatchSummary } from "../api/types";
import { PullRequestLink } from "./PullRequestLink";

interface ChangeTabProps {
  repo: RepoContext;
  /** The watch shown, once it has loaded. */
  watch: Watch | null;
  selectedId: string | null;
  readOnly: boolean;
  onSelect: (watchId: string) => void;
  onWatchPullRequest: (pullRequestId: number) => Promise<void>;
  onBringIn: (sessionId: string, watchId: string) => Promise<void>;
  /** The selected watch's page: banner, map and follow-ups. */
  children: ReactNode;
}

/** One change at a time: the selected watch's page, with the repo's other watches and a box to watch a pull request beside it. */
export function ChangeTab({ repo, watch, selectedId, readOnly, onSelect, onWatchPullRequest, onBringIn, children }: ChangeTabProps) {
  return (
    <div className="change-layout">
      <div className="change-main">
        {repo.watches.length === 0 && (
          <div className="pane-message">
            Nothing is watched in {repo.label} yet. Watch a pull request by its number, or ask the agent to watch one.
          </div>
        )}
        {repo.watches.length > 0 && watch === null && <div className="pane-message">Reading the change…</div>}
        {watch !== null && children}
      </div>
      <aside className="change-aside" aria-label="Changes watched in this repo">
        <h2>Watched changes</h2>
        {repo.watches.length > 0 && (
          <ul className="watch-list">
            {repo.watches.map((item) => (
              <WatchItem key={item.id} item={item} selected={item.id === selectedId} onSelect={() => onSelect(item.id)} />
            ))}
          </ul>
        )}
        {!readOnly && <WatchPullRequestForm onWatch={onWatchPullRequest} />}
        {!readOnly && <EarlierWatches repoName={repo.label} onBringIn={onBringIn} />}
      </aside>
    </div>
  );
}

function WatchItem({ item, selected, onSelect }: { item: WatchSummary; selected: boolean; onSelect: () => void }) {
  return (
    <li>
      <button
        type="button"
        className={`watch-item level-${item.level}${selected ? " selected" : ""}`}
        aria-current={selected ? "true" : undefined}
        title="Show this change on the map"
        onClick={onSelect}
      >
        <span className={`level-dot level-${item.level}`} aria-hidden />
        <span className="watch-item-text">
          <strong>{item.title}</strong>
          <span className="hint">{item.pullRequestId !== null ? `PR ${item.pullRequestId}` : item.commit.slice(0, 7)}</span>
          <span>{item.statusLine}</span>
        </span>
      </button>
    </li>
  );
}

/** Watches of this repo that earlier Claude sessions left open, read once when the repo is shown. */
function EarlierWatches({ repoName, onBringIn }: { repoName: string; onBringIn: (sessionId: string, watchId: string) => Promise<void> }) {
  const [sessions, setSessions] = useState<EarlierSession[]>([]);
  const [busy, run] = useBusy();
  useEffect(() => {
    let current = true;
    api.getEarlier().then(
      (found) => current && setSessions(found),
      () => current && setSessions([]),
    );
    return () => {
      current = false;
    };
  }, [repoName]);

  const items = sessions.flatMap((session) =>
    session.watches.filter((w) => w.repoName === repoName).map((w) => ({ session, watch: w })),
  );
  if (items.length === 0) return null;
  return (
    <section className="earlier-watches" aria-label="Watches from earlier sessions">
      <h3>From earlier sessions</h3>
      <ul className="watch-list">
        {items.map(({ session, watch }) => (
          <li key={`${session.sessionId}/${watch.id}`} className="earlier-watch">
            <span className="watch-item-text">
              <strong>{watch.title}</strong>
              <span className="hint">
                {watch.pullRequestId !== null && (
                  <>
                    <PullRequestLink id={watch.pullRequestId} url={watch.pullRequestUrl} />
                    {" · "}
                  </>
                )}
                last changed {new Date(session.lastChanged).toLocaleString()}
              </span>
            </span>
            <button
              type="button"
              className="secondary"
              disabled={busy || session.running}
              title={session.running ? "That session still runs ExoRelease, so its watch stays there" : "Move this watch, with its follow-ups and threads, into this session"}
              onClick={() =>
                void run(async () => {
                  await onBringIn(session.sessionId, watch.id);
                  setSessions((all) =>
                    all.map((s) => (s === session ? { ...s, watches: s.watches.filter((w) => w.id !== watch.id) } : s)),
                  );
                })
              }
            >
              Bring here
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}

function WatchPullRequestForm({ onWatch }: { onWatch: (pullRequestId: number) => Promise<void> }) {
  const [text, setText] = useState("");
  const [busy, run] = useBusy();
  const number = Number.parseInt(text.trim().replace(/^#|^PR\s*/i, ""), 10);
  const valid = Number.isInteger(number) && number > 0;
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!valid) return;
    void run(async () => {
      await onWatch(number);
      setText("");
    });
  };
  return (
    <form className="watch-form" onSubmit={submit}>
      <label htmlFor="watch-pull-request">Watch a pull request</label>
      <span className="watch-form-row">
        <input
          id="watch-pull-request"
          inputMode="numeric"
          placeholder="Pull request number, such as 112852"
          value={text}
          onChange={(event) => setText(event.target.value)}
        />
        <button type="submit" className="secondary" disabled={busy || !valid} title="Watch this pull request, active or completed, until it is released">
          Watch
        </button>
      </span>
    </form>
  );
}
