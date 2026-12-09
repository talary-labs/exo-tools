import { AgentStatus, ContextSwitcher, ToolHeader, type AgentActivityKind, type SwitcherEntry } from "@exo/ui";
import { useEffect, useState } from "react";
import type { FinishChoices, PullRequestLink, Review, ReviewMode, SessionReview } from "../api/types";
import type { ThemeChoice } from "../lib/prefs";
import { useBusy } from "../lib/useBusy";
import { FinishDialog } from "./FinishDialog";
import { AzureDevOpsIcon, BranchIcon, ExoCodeIcon, FolderIcon, HelpIcon, PullRequestIcon } from "./icons";

interface HeaderProps {
  review: Review;
  drafts: number;
  activity: AgentActivityKind;
  readOnly: boolean;
  onSend: () => Promise<void>;
  onFinish: (choices: FinishChoices) => Promise<void>;
  onReopen: () => Promise<void>;
  onModeChange: (mode: ReviewMode) => Promise<void>;
  onOpenFolder: () => Promise<void>;
  theme: ThemeChoice;
  onThemeChange: (theme: ThemeChoice) => void;
  onQuickStart: () => void;
  /** Every review of the session; null until loaded, when the drop-down shows this review only. */
  sessionReviews?: SessionReview[] | null;
  onSwitchReview?: (reviewId: string) => void;
}

export const modeHints = {
  workingTree: "Show the code as it is on disk now, uncommitted edits included. The page updates each time you save a file.",
  committed: "Show only the code in the branch's commits. Uncommitted edits are left out.",
};

export const sendHint =
  "Send your draft comments to the agent in one batch. The agent makes the changes and replies in the threads.";

export const finishHint =
  "End the review. Drafts are sent with it, and the agent handles them, closes the review and sums up what it changed. You can also ask the agent to request a human review of the pull request.";

export const openFolderHint = (repoRoot: string) => `Open ${repoRoot} in the file manager of this computer.`;

export const reopenHint = "Undo the finish, so the agent waits for your comments again.";

export const notCheckedOutReason = "Branch is not checked out, so only committed code can be shown";

export function Header({
  review,
  drafts,
  activity,
  readOnly,
  onSend,
  onFinish,
  onReopen,
  onModeChange,
  onOpenFolder,
  theme,
  onThemeChange,
  onQuickStart,
  sessionReviews = null,
  onSwitchReview = () => {},
}: HeaderProps) {
  const viewed = review.files.filter((f) => f.viewed).length;
  const total = review.files.length;
  const percent = total === 0 ? 0 : Math.round((viewed / total) * 100);
  const [busy, act] = useBusy();
  const [finishing, setFinishing] = useState(false);

  // A dialog left open when the page went read only must not come back when it is writable again.
  useEffect(() => {
    if (readOnly) setFinishing(false);
  }, [readOnly]);

  useEffect(() => {
    document.title = `${tabName(review.repoName)} · ${review.branch}`;
  }, [review.repoName, review.branch]);

  const workingTree = review.mode === "workingTree";
  const notCheckedOut = review.modeReason === "branch-not-checked-out";
  const showUncommittedWarning = !workingTree && !notCheckedOut && review.uncommittedCount > 0;
  const reviews = sessionReviews ?? [thisReview(review)];

  return (
    <ToolHeader
      icon={<ExoCodeIcon />}
      name="ExoCode"
      switcher={<ContextSwitcher label="Review" entries={reviewEntries(reviews)} current={review.id} onChange={onSwitchReview} />}
      summary={sessionSummary(reviews)}
      theme={theme}
      onThemeChange={onThemeChange}
      status={<AgentStatus kind={activity} closedLabel="Review closed" />}
      drafts={drafts}
      readOnly={readOnly}
      onSend={onSend}
      sendHint={sendHint}
      actions={
        <>
          <button type="button" className="secondary quick-start-button" title="How to use ExoCode with Claude" onClick={onQuickStart}>
            <HelpIcon />
            Quick start
          </button>
          {review.finished ? (
            <button type="button" className="secondary" disabled={readOnly || busy} title={reopenHint} onClick={() => void act(onReopen)}>
              Reopen review
            </button>
          ) : (
            <button type="button" className="finish" disabled={readOnly || busy} title={finishHint} onClick={() => setFinishing(true)}>
              Finish review
            </button>
          )}
          {finishing && !readOnly && (
            <FinishDialog
              drafts={drafts}
              pullRequest={review.pullRequest}
              onCancel={() => setFinishing(false)}
              onFinish={(choices) => {
                setFinishing(false);
                void act(() => onFinish(choices));
              }}
            />
          )}
        </>
      }
    >
      <div className="header-meta">
        <RepoName review={review} />
        <OpenFolderButton repoRoot={review.repoRoot} onOpen={onOpenFolder} />
        <PullRequestState pullRequest={review.pullRequest} />
        <span className="branches">
          <BranchRef name={review.branch} url={branchWebUrl(review.repoUrl, review.branch)} />
          <span className="arrow" aria-label="into">
            →
          </span>
          <BranchRef
            name={review.base}
            title={review.baseRef}
            url={review.baseRef === review.base ? null : branchWebUrl(review.repoUrl, review.base)}
          />
        </span>
        {review.finished && (
          <span className="finished-tag" role="status" aria-label={`Finished at ${review.finished.head.slice(0, 7)}`}>
            Finished at {review.finished.head.slice(0, 7)}
          </span>
        )}
        {review.mode !== undefined && (
          <ModeSwitch mode={review.mode} disabledReason={notCheckedOut ? notCheckedOutReason : null} readOnly={readOnly} onChange={onModeChange} />
        )}
        <span className="spacer" />
        <span className="progress" title={`${percent}% viewed`}>
          <span className="progress-text">
            {viewed} / {total} viewed
          </span>
          <span className="progress-bar">
            <span className="progress-fill" style={{ width: `${percent}%` }} />
          </span>
        </span>
      </div>
      {(review.baseStale || showUncommittedWarning || notCheckedOut) && (
        <div className="warnings">
          {review.baseStale && (
            <span className="warning" role="status">
              ⚠ Could not update <code>{review.baseRef}</code>; the base may be stale.
            </span>
          )}
          {notCheckedOut && (
            <span className="warning info" role="status">
              {notCheckedOutReason}.
            </span>
          )}
          {showUncommittedWarning && (
            <span className="warning" role="status">
              ⚠ {review.uncommittedCount} uncommitted {review.uncommittedCount === 1 ? "file is" : "files are"} not in this review.{" "}
              {readOnly || review.mode === undefined ? (
                "Switch to Working tree to see all files."
              ) : (
                <>
                  <button type="button" className="link-button" title={modeHints.workingTree} onClick={() => void onModeChange("workingTree")}>
                    Switch to Working tree
                  </button>{" "}
                  to see all files.
                </>
              )}
            </span>
          )}
        </div>
      )}
    </ToolHeader>
  );
}

const thisReview = (review: Review): SessionReview => ({
  id: review.id,
  repoName: review.repoName,
  branch: review.branch,
  base: review.base,
  worktree: null,
  closed: review.closed,
  level: review.closed || review.finished ? "done" : "in-progress",
});

/** One entry per review; the reviews of a repo with more than one are listed together under the repo. */
export function reviewEntries(reviews: readonly SessionReview[]): SwitcherEntry[] {
  const perRepo = new Map<string, number>();
  for (const r of reviews) perRepo.set(r.repoName, (perRepo.get(r.repoName) ?? 0) + 1);
  return reviews.map((r) => ({
    id: r.id,
    kind: "Review",
    label: `${r.repoName} · ${r.branch}`,
    level: r.level,
    hint: r.worktree ? `worktree: ${r.worktree}` : null,
    group: (perRepo.get(r.repoName) ?? 0) > 1 ? r.repoName : null,
  }));
}

/** For example "Session: 2 reviews, 1 needs you". */
export function sessionSummary(reviews: readonly SessionReview[]): string {
  const needsYou = reviews.filter((r) => r.level === "needs-you").length;
  return `Session: ${reviews.length} ${reviews.length === 1 ? "review" : "reviews"}${needsYou > 0 ? `, ${needsYou} needs you` : ""}`;
}

/** The repo name from its second-to-last dot on, to tell many open tabs apart. */
export function tabName(repoName: string): string {
  const parts = repoName.split(".");
  return parts.length > 2 ? parts.slice(-2).join(".") : repoName;
}

/** The repo name, linking to the repo's web page in a new window when its remote has one. */
function RepoName({ review }: { review: Review }) {
  const title = review.repoUrl ? `${review.repoRoot}\nOpen ${review.repoUrl}` : review.repoRoot;
  return (
    <span className="repo-ref" title={title}>
      {review.repoUrl ? (
        <a href={review.repoUrl} target="_blank" rel="noreferrer" title={title}>
          {review.repoName}
        </a>
      ) : (
        review.repoName
      )}
    </span>
  );
}

const isAzureDevOps = (repoUrl: string | null | undefined) => repoUrl?.includes("/_git/") === true;

/** The branch's page on the repo's web host, or null when the host's address form is not known. */
export function branchWebUrl(repoUrl: string | null | undefined, branch: string): string | null {
  if (!repoUrl) return null;
  if (isAzureDevOps(repoUrl)) return `${repoUrl}?version=GB${encodeURIComponent(branch)}`;
  const host = new URL(repoUrl).hostname;
  if (host === "github.com" || host === "gitlab.com") return `${repoUrl}/tree/${branch.split("/").map(encodeURIComponent).join("/")}`;
  return null;
}

/** A branch name, linking to its web page in a new window when there is one. */
function BranchRef({ name, url, title }: { name: string; url: string | null; title?: string }) {
  const hint = url ? `${title ?? name}\nOpen ${url}` : title;
  return (
    <code className="ref" title={hint}>
      {url ? (
        <a href={url} target="_blank" rel="noreferrer" title={hint}>
          {name}
        </a>
      ) : (
        name
      )}
    </code>
  );
}

/** "Open" or "Draft" with a link to the pull request, or "No PR" when the branch has none. */
function PullRequestState({ pullRequest }: { pullRequest: PullRequestLink | null }) {
  if (pullRequest === null) {
    return (
      <span className="pr-state pr-state-none" title="No open pull request from this branch">
        <PullRequestIcon />
        No PR
      </span>
    );
  }
  const draft = pullRequest.isDraft;
  return (
    <span className="pr">
      <span className={`pr-state ${draft ? "pr-state-draft" : "pr-state-open"}`}>
        <PullRequestIcon />
        {draft ? "Draft" : "Open"}
      </span>
      <a className="pr-link" href={pullRequest.url} target="_blank" rel="noreferrer" title={pullRequest.title}>
        {isAzureDevOps(pullRequest.url) && <AzureDevOpsIcon />}
        <span className="pr-id">PR {pullRequest.id}</span>
        <span className="pr-title">{pullRequest.title}</span>
      </a>
    </span>
  );
}

/** Stays usable on a closed review, as showing the folder changes nothing. */
function OpenFolderButton({ repoRoot, onOpen }: { repoRoot: string; onOpen: () => Promise<void> }) {
  const [opening, run] = useBusy();
  return (
    <button
      type="button"
      className="secondary open-folder-button"
      disabled={opening}
      title={openFolderHint(repoRoot)}
      onClick={() => void run(onOpen)}
    >
      <FolderIcon />
      Open folder
    </button>
  );
}

interface ModeSwitchProps {
  mode: ReviewMode;
  /** Set when the switch cannot be used. */
  disabledReason: string | null;
  readOnly: boolean;
  onChange: (mode: ReviewMode) => Promise<void>;
}

function ModeSwitch({ mode, disabledReason, readOnly, onChange }: ModeSwitchProps) {
  const [switching, run] = useBusy();
  const disabled = disabledReason !== null || readOnly || switching;

  const choose = async (next: ReviewMode) => {
    if (next !== mode) await run(() => onChange(next));
  };

  return (
    <span className="review-mode" title={disabledReason ?? undefined}>
      <span className="segmented" role="group" aria-label="Code shown">
        <button
          type="button"
          aria-pressed={mode === "workingTree"}
          disabled={disabled}
          title={disabledReason ?? modeHints.workingTree}
          onClick={() => void choose("workingTree")}
        >
          <FolderIcon />
          Working tree
        </button>
        <button
          type="button"
          aria-pressed={mode === "committed"}
          disabled={disabled}
          title={disabledReason ?? modeHints.committed}
          onClick={() => void choose("committed")}
        >
          <BranchIcon />
          Committed
        </button>
      </span>
    </span>
  );
}
