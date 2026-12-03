import { LinkExternalIcon, ThreadButton, type ThreadButtonInfo } from "@exo/ui";
import type { AttentionStrip, StatusBanner, Watch } from "../api/types";
import { duration, minutesSince, stateLabel } from "./layout";
import { PullRequestLink } from "./PullRequestLink";
import { StateMark } from "./StageNode";

interface StatusBannerViewProps {
  watch: Watch;
  threads: ThreadButtonInfo;
  onThread: () => void;
  onAction: (banner: StatusBanner) => void;
  onStrip: (strip: AttentionStrip) => void;
}

const actionHint: Record<string, string> = {
  link: "Open it in Azure DevOps in a new tab",
  log: "Show the log of the failed stage",
  "follow-ups": "Go to the follow-ups that wait for your confirm",
};

/** Where the change is now, in plain words, coloured by its state, with the one action that moves it on. */
export function StatusBannerView({ watch, threads, onThread, onAction, onStrip }: StatusBannerViewProps) {
  const { banner } = watch;
  const since = minutesSince(banner.since);
  return (
    <>
      <div className={`status-banner anchorable level-${banner.level}`} role="status" aria-label={banner.text}>
        <ThreadButton info={threads} anchorLabel={`the change ${watch.title}`} onClick={onThread} />
        <span className={`stage-node large status-banner-icon state-${banner.state}`} title={stateLabel[banner.state]} aria-hidden>
          <StateMark state={banner.state} />
        </span>
        <div className="status-banner-main">
          <strong>{banner.text}</strong>
          <span className="status-banner-change">
            {watch.title}
            {watch.pullRequestId !== null && (
              <>
                {" · "}
                <PullRequestLink id={watch.pullRequestId} url={watch.pullRequestUrl} />
              </>
            )}{" "}
            · {watch.commit ? <code>{watch.commit.slice(0, 7)}</code> : "not merged yet"}
          </span>
          <span className="status-banner-detail">
            {since !== null && `${duration(since)}`}
            {since !== null && banner.detail && " · "}
            {banner.detail}
          </span>
        </div>
        {banner.action && (
          <button type="button" className={banner.level === "done" ? "finish" : "primary"} title={actionHint[banner.action.kind]} onClick={() => onAction(banner)}>
            {banner.action.label}
            {banner.action.kind === "link" && <LinkExternalIcon />}
          </button>
        )}
      </div>
      {watch.strips.map((strip) => (
        <div key={strip.stageKey} className="attention-strip" role="alert">
          <span>{strip.text} · needs you</span>
          <span className="spacer" />
          <button type="button" className="link-button" title="Show the log of the failed stage" onClick={() => onStrip(strip)}>
            Show failed log
          </button>
        </div>
      ))}
    </>
  );
}
