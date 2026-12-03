import { SessionTab } from "@exo/ui";
import type { RepoContext } from "../api/types";
import { environmentLabel, stateLabel } from "../watch/layout";
import { PullRequestLink } from "../watch/PullRequestLink";

interface ReleaseSessionTabProps {
  contexts: RepoContext[];
  onOpenRepo: (repoId: string) => void;
  onOpenWatch: (repoId: string, watchId: string) => void;
}

/** Every repo of the session, the ones that need you first; each card lists its watched changes. */
export function ReleaseSessionTab({ contexts, onOpenRepo, onOpenWatch }: ReleaseSessionTabProps) {
  return (
    <SessionTab
      contexts={contexts}
      kindPlural="repos"
      emptyText="No repo is open yet. Ask the agent to open ExoRelease for a repo."
      renderBody={(repo) =>
        repo.watches.length > 0 && (
          <ul className="session-watches" aria-label={`Changes watched in ${repo.label}`}>
            {repo.watches.map((watch) => (
              <li key={watch.id} className={`level-${watch.level}`}>
                <span className={`level-dot level-${watch.level}`} aria-hidden />
                <div className="session-watch-text">
                  <strong>{watch.statusLine}</strong>
                  <span className="hint">
                    {watch.title}
                    {watch.pullRequestId !== null && (
                      <>
                        {" · "}
                        <PullRequestLink id={watch.pullRequestId} url={watch.pullRequestUrl} />
                      </>
                    )}
                  </span>
                </div>
                <span className="env-chips">
                  {watch.environments.map((chip) => (
                    <span key={chip.environment} className={`env-chip env-${chip.environment} state-${chip.state}`} title={stateLabel[chip.state]}>
                      {environmentLabel(chip.environment)}
                    </span>
                  ))}
                </span>
                <button type="button" className="secondary" title="Open the release map of this change" onClick={() => onOpenWatch(repo.id, watch.id)}>
                  Open watch view
                </button>
              </li>
            ))}
          </ul>
        )
      }
      renderActions={(repo) => (
        <button type="button" className="secondary" title="Show every pipeline of this repo" onClick={() => onOpenRepo(repo.id)}>
          Pipelines
        </button>
      )}
    />
  );
}
