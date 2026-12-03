import { useEffect, useMemo, useRef, useState } from "react";
import { api, isReviewClosedError } from "../api/client";
import type { Commit, CommitList, ReviewFile, Thread } from "../api/types";
import { plural, shortSha } from "../lib/format";
import type { DiffLayout } from "../lib/prefs";
import type { ColorScheme } from "../lib/useColorScheme";
import { AllChangesPane } from "./AllChangesPane";
import { describeError } from "./describeError";

/** The name the address and the server use for the changes not committed yet. */
export const uncommitted = "uncommitted";

interface CommitsPaneProps {
  reviewId: string;
  /** The branch tip and working tree version; the list loads again when either changes. */
  head: string;
  version: string | null;
  /** The review's own files, to tell which threads a commit's file can show. */
  reviewFiles: ReviewFile[];
  threads: Thread[];
  layout: DiffLayout;
  scheme: ColorScheme;
  refreshToken: number;
  /** The commit shown, `uncommitted`, or null for the list. */
  commit: string | null;
  onCommitChange: (commit: string | null) => void;
  onLayoutChange: (layout: DiffLayout) => void;
  onError: (message: string) => void;
}

/** "just now", "5 min ago", "3 h ago", "2 days ago", then the date. */
export function commitAge(iso: string, now: number): string {
  const at = Date.parse(iso);
  if (Number.isNaN(at)) return "";
  const minutes = Math.floor((now - at) / 60_000);
  if (minutes < 1) return "just now";
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours} h ago`;
  const days = Math.floor(hours / 24);
  if (days < 30) return days === 1 ? "yesterday" : `${days} days ago`;
  return new Date(at).toLocaleDateString();
}

/**
 * The commits listed before the one the developer saw last, which are new to them. None the first time; all of them
 * when that commit left the branch, as after a rebase.
 */
export function newCommits(commits: Commit[], seen: string | null): Set<string> {
  if (seen === null) return new Set();
  const index = commits.findIndex((c) => c.sha === seen);
  return new Set((index < 0 ? commits : commits.slice(0, index)).map((c) => c.sha));
}

/**
 * The threads a commit's file can show: those on the review's version of the file, when the commit's version is
 * that version, so no thread sits on lines the commit does not have.
 */
export function threadsForCommit(files: ReviewFile[], reviewFiles: ReviewFile[], threads: Thread[]): Thread[] {
  const same = new Set(
    files.filter((file) => file.headBlob !== null && reviewFiles.some((own) => own.path === file.path && own.headBlob === file.headBlob)).map((f) => f.path),
  );
  return threads.filter((thread) => thread.file !== null && same.has(thread.file) && thread.side === "head");
}

/** The branch's commits, newest first, and one commit's changes when one is chosen. */
export function CommitsPane(props: CommitsPaneProps) {
  const { reviewId, head, version, commit, onCommitChange, onError } = props;
  const [list, setList] = useState<CommitList | null>(null);
  // The commit seen before the tab opened, kept while it is open so the marks do not vanish on the first save.
  const baseline = useRef<string | null | undefined>(undefined);
  const reportError = useRef(onError);
  reportError.current = onError;

  useEffect(() => {
    let cancelled = false;
    api.getCommits(reviewId).then(
      (loaded) => {
        if (cancelled) return;
        if (baseline.current === undefined) baseline.current = loaded.seen;
        setList(loaded);
        const newest = loaded.commits[0]?.sha;
        if (newest !== undefined && newest !== loaded.seen) {
          api.seeCommits(reviewId, newest).catch((error: unknown) => {
            if (!isReviewClosedError(error)) reportError.current(`Could not save the commits you saw. ${describeError(error)}`);
          });
        }
      },
      (error: unknown) => !cancelled && reportError.current(`Could not load the commits. ${describeError(error)}`),
    );
    return () => {
      cancelled = true;
    };
  }, [reviewId, head, version]);

  // A short id, as in an agent's "Done in `3052d6e`", opens as the full commit it names.
  const full = commit !== null && commit !== uncommitted && list !== null ? list.commits.find((c) => c.sha.startsWith(commit))?.sha : undefined;
  useEffect(() => {
    if (full !== undefined && full !== commit) onCommitChange(full);
  }, [full, commit, onCommitChange]);

  if (list === null) return <div className="pane-message">Loading commits…</div>;
  if (full !== undefined && full !== commit) return <div className="pane-message">Opening the commit…</div>;
  if (commit !== null) return <CommitView {...props} list={list} />;

  const fresh = newCommits(list.commits, baseline.current ?? null);
  const now = Date.now();
  return (
    <div className="commits">
      {list.commits.length === 0 && list.uncommittedFiles === 0 ? (
        <div className="pane-message">This branch has no commits since its base.</div>
      ) : (
        <ol className="commit-list" aria-label="Commits">
          {list.uncommittedFiles > 0 && (
            <li>
              <button type="button" className="commit-row uncommitted" onClick={() => onCommitChange(uncommitted)}>
                <span className="commit-sha">—</span>
                <span className="commit-subject">Not committed</span>
                <span className="commit-meta">Changes in the working tree</span>
                <span className="commit-files">{plural(list.uncommittedFiles, "file", "files")}</span>
              </button>
            </li>
          )}
          {list.commits.map((c) => (
            <li key={c.sha}>
              <button type="button" className={`commit-row${fresh.has(c.sha) ? " new" : ""}`} onClick={() => onCommitChange(c.sha)}>
                <span className="commit-sha">{shortSha(c.sha)}</span>
                <span className="commit-subject">
                  {c.subject}
                  {fresh.has(c.sha) && (
                    <span className="new-tag" title="Made since you last opened the Commits tab">
                      New
                    </span>
                  )}
                </span>
                <span className="commit-meta" title={new Date(c.authoredAt).toLocaleString()}>
                  {c.author} · {commitAge(c.authoredAt, now)}
                </span>
                <span className="commit-files">{plural(c.fileCount, "file", "files")}</span>
              </button>
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}

/** One commit's files, each as a diff against the commit before it. */
function CommitView({ reviewId, commit, list, reviewFiles, threads, onCommitChange, onError, ...view }: CommitsPaneProps & { list: CommitList }) {
  const [files, setFiles] = useState<ReviewFile[] | null>(null);
  const reportError = useRef(onError);
  reportError.current = onError;
  const chosen = commit!;
  const summary = list.commits.find((c) => c.sha === chosen);

  useEffect(() => {
    let cancelled = false;
    setFiles(null);
    api.getCommitFiles(reviewId, chosen).then(
      (loaded) => !cancelled && setFiles(loaded),
      (error: unknown) => {
        if (cancelled) return;
        reportError.current(`Could not load the commit. ${describeError(error)}`);
        setFiles([]);
      },
    );
    return () => {
      cancelled = true;
    };
  }, [reviewId, chosen, list]);

  const shownThreads = useMemo(() => (files ? threadsForCommit(files, reviewFiles, threads) : []), [files, reviewFiles, threads]);

  return (
    <div className="commit-view">
      <div className="commit-view-header">
        <button type="button" className="secondary" onClick={() => onCommitChange(null)}>
          ← All commits
        </button>
        {chosen === uncommitted ? (
          <span className="commit-subject">Not committed</span>
        ) : (
          <>
            <span className="commit-sha">{shortSha(chosen)}</span>
            <span className="commit-subject">{summary?.subject ?? "This commit is no longer on the branch."}</span>
          </>
        )}
        <span className="spacer" />
        <span className="commit-hint">To comment or tick files, use Changed Files.</span>
      </div>
      {files === null ? (
        <div className="pane-message">Loading the commit…</div>
      ) : (
        <AllChangesPane
          {...view}
          reviewId={reviewId}
          files={files}
          threads={shownThreads}
          readOnly
          viewedTicks={false}
          onToggleViewed={() => undefined}
          emptyText="This commit changes no files."
        />
      )}
    </div>
  );
}
