import { useEffect, useMemo, useReducer, useRef, useState, type ReactNode } from "react";
import { RichText } from "../lib/RichText";
import { contentCache, contentRequests, type ContentRequest } from "../api/contentCache";
import type { FileContent, ReviewFile, Side, Thread } from "../api/types";
import { ListedThreads } from "../comments/ThreadView";
import { highlightRanges, lineCount, placeThreads, type LineRange } from "../comments/threads";
import { formatSize } from "../lib/format";
import type { DiffLayout } from "../lib/prefs";
import type { ColorScheme } from "../lib/useColorScheme";
import { useWrapLines } from "../lib/useWrapLines";
import { lineNumberSelector, useShownPointer } from "../pointers/pointer";
import { CodeView } from "./CodeView";
import { DiffPane } from "./DiffPane";
import { ImageCompare, isImage, isSvg } from "./ImageCompare";
import { StatusBadge } from "./FileTree";
import { BookIcon, WrapIcon } from "./icons";

interface FilePaneProps {
  reviewId: string;
  path: string;
  /** Null for an unchanged file opened from the whole repo. */
  change: ReviewFile | null;
  layout: DiffLayout;
  scheme: ColorScheme;
  refreshToken: number;
  threads: Thread[];
  readOnly: boolean;
  onLayoutChange: (layout: DiffLayout) => void;
  onToggleViewed: (path: string, viewed: boolean) => void;
  /** False where a viewed tick means nothing, such as one commit's changes. */
  viewedTicks?: boolean;
}

const isMarkdown = (path: string) => /\.(md|markdown)$/i.test(path);

/** A new or deleted file has lines on one side only, so it shows inline whatever layout the developer chose. */
const oneSided = (change: ReviewFile | null) => change?.status === "added" || change?.status === "deleted";

/** Diffs longer than this wait for a click, since building and drawing them can stall the page. */
export const largeDiffLines = 2000;

/** The files whose large diff the developer chose to load, by review, kept while the page is open. */
const loadedLargeDiffs = new Set<string>();

type Loaded =
  | { state: "loading" }
  | { state: "error"; message: string }
  | { state: "ready"; base: FileContent | null; head: FileContent | null };

/** What the body shows, which decides the lines threads can sit on. */
type View =
  | { kind: "message"; node: ReactNode }
  | { kind: "diff"; base: string; head: string }
  | { kind: "code"; head: string };

export function FilePane(props: FilePaneProps) {
  const { reviewId, path, change, refreshToken, threads } = props;
  const [force, setForce] = useState(false);
  const [preview, setPreview] = useState(false);
  const diffKey = `${reviewId}|${path}`;
  const [, rerender] = useReducer((n: number) => n + 1, 0);
  const [loaded, setLoaded] = useState<Loaded>(
    () => cachedContent(reviewId, path, contentRequests(change?.status ?? null, change?.baseBlob ?? null, change?.headBlob ?? null)) ?? { state: "loading" },
  );

  const status = change?.status ?? null;
  const binary = change?.binary ?? false;
  const baseBlob = change?.baseBlob ?? null;
  const headBlob = change?.headBlob ?? null;

  useEffect(() => {
    if (binary) return;
    const requests = contentRequests(status, baseBlob, headBlob);
    const cached = force ? null : cachedContent(reviewId, path, requests);
    if (cached) {
      setLoaded(cached);
      return;
    }
    let cancelled = false;
    const load = (side: Side) => {
      const request = requests.find((r) => r.side === side);
      return request ? contentCache.get(reviewId, path, side, request.blob, force) : null;
    };
    Promise.all([load("base"), load("head")]).then(
      ([base, head]) => !cancelled && setLoaded({ state: "ready", base, head }),
      (error: unknown) => !cancelled && setLoaded({ state: "error", message: `Could not load ${path}. ${String(error)}` }),
    );
    return () => {
      cancelled = true;
    };
  }, [reviewId, path, status, binary, force, refreshToken, baseBlob, headBlob]);

  const loadLargeDiff = () => {
    loadedLargeDiffs.add(diffKey);
    rerender();
  };
  const image = isImage(path) ? <ImageCompare reviewId={reviewId} path={path} change={change} /> : null;
  const view = viewFor(change, loaded, binary, image, () => setForce(true), loadedLargeDiffs.has(diffKey) ? null : loadLargeDiff);

  const baseText = view.kind === "diff" ? view.base : null;
  const headText = view.kind === "message" ? null : view.head;
  const placement = useMemo(() => {
    const counts: Partial<Record<Side, number>> = {};
    if (baseText !== null) counts.base = lineCount(baseText);
    if (headText !== null) counts.head = lineCount(headText);
    return placeThreads(threads, path, counts);
  }, [threads, path, baseText, headText]);

  const highlights = useMemo(() => highlightRanges(placement.placed), [placement]);

  const shown = useShownPointer();
  const pointer = shown !== null && shown.file === path ? shown : null;
  const viewCounts: Partial<Record<Side, number>> | null =
    view.kind === "diff"
      ? { base: lineCount(view.base), head: lineCount(view.head) }
      : view.kind === "code"
        ? { head: lineCount(view.head) }
        : null;
  const pointerCount = pointer && viewCounts ? viewCounts[pointer.side] : undefined;
  const pointerRange = useMemo<LineRange | null>(
    () =>
      pointer && pointerCount !== undefined && pointer.endLine <= pointerCount
        ? { side: pointer.side, startLine: pointer.startLine, endLine: pointer.endLine }
        : null,
    [pointer?.side, pointer?.startLine, pointer?.endLine, pointerCount],
  );
  const pointerMissing = pointer !== null && viewCounts !== null && pointerRange === null;
  usePointerScroll(pointerRange);

  const svg = isSvg(path) && view.kind !== "message";
  const canPreview = svg || (isMarkdown(path) && headText !== null && headText !== "");
  const previewing = canPreview && preview && pointer === null;
  const showsLines = view.kind !== "message" && !previewing;

  return (
    <div className="file-view">
      <FileHeader
        {...props}
        preview={canPreview ? { on: previewing, toggle: () => setPreview(!previewing), title: svg ? "Show the SVG as a picture" : "Show the Markdown as rendered text" } : null}
        wrapToggle={showsLines}
      />
      <div className="file-body">
        {pointerMissing && (
          <p className="pointer-missing" role="status">
            {pointer.startLine === pointer.endLine
              ? `Line ${pointer.startLine} no longer exists in this file.`
              : `Lines ${pointer.startLine}-${pointer.endLine} no longer exist in this file.`}
          </p>
        )}
        <ListedThreads threads={placement.listed} />
        {view.kind === "message" ? (
          view.node
        ) : previewing && svg ? (
          image
        ) : previewing ? (
          <div className="markdown-preview comment-body">
            <RichText text={view.head} />
          </div>
        ) : view.kind === "code" ? (
          <CodeView path={path} code={view.head} placed={placement.placed} highlights={highlights} pointer={pointerRange} />
        ) : (
          <DiffPane
            oldPath={change?.oldPath ?? path}
            newPath={path}
            oldContent={view.base}
            newContent={view.head}
            layout={oneSided(change) ? "unified" : props.layout}
            scheme={props.scheme}
            placed={placement.placed}
            highlights={highlights}
            pointer={pointerRange}
          />
        )}
      </div>
    </div>
  );
}

/** Scrolls the first pointed line to the middle of the view once it is rendered, once per range. */
function usePointerScroll(range: LineRange | null) {
  const done = useRef<string | null>(null);
  const key = range === null ? null : `${range.side}:${range.startLine}-${range.endLine}`;
  useEffect(() => {
    if (range === null || key === done.current) return;
    const selector = lineNumberSelector(range.side, range.startLine);
    const reveal = () => {
      const element = document.querySelector(`.file-pane .file-body :is(${selector})`);
      if (element === null) return false;
      element.scrollIntoView({ block: "center" });
      done.current = key;
      return true;
    };
    if (reveal()) return;
    const observer = new MutationObserver(() => {
      if (reveal()) observer.disconnect();
    });
    observer.observe(document.body, { childList: true, subtree: true });
    const timer = window.setTimeout(() => observer.disconnect(), 10_000);
    return () => {
      observer.disconnect();
      window.clearTimeout(timer);
    };
  }, [key]);
}

/** The Preview button of a Markdown or SVG file, which shows the file rendered in place of its lines. */
interface PreviewToggle {
  on: boolean;
  toggle: () => void;
  /** What the button shows when turned on. */
  title: string;
}

function FileHeader({
  path,
  change,
  layout,
  readOnly,
  onLayoutChange,
  onToggleViewed,
  viewedTicks = true,
  preview,
  wrapToggle,
}: FilePaneProps & { preview: PreviewToggle | null; wrapToggle: boolean }) {
  const [wrap, setWrap] = useWrapLines();
  return (
    <div className="file-header">
      {change && <StatusBadge status={change.status} />}
      <span className="file-path" title={path}>
        {change?.oldPath ? (
          <>
            <span className="old-path">{change.oldPath}</span>
            <span className="arrow"> → </span>
            {path}
          </>
        ) : (
          path
        )}
      </span>
      {!change && <span className="unchanged-tag">unchanged</span>}
      <span className="spacer" />
      {preview && (
        <button
          type="button"
          className="secondary preview-toggle"
          aria-pressed={preview.on}
          title={preview.on ? "Show the lines, to comment on them" : preview.title}
          onClick={preview.toggle}
        >
          <BookIcon />
          Preview
        </button>
      )}
      {wrapToggle && (
        <button
          type="button"
          className="secondary wrap-toggle"
          aria-pressed={wrap}
          title={wrap ? "Keep each line on one row, and scroll sideways" : "Wrap lines wider than the view onto more rows"}
          onClick={() => setWrap(!wrap)}
        >
          <WrapIcon />
          Wrap
        </button>
      )}
      {change && (
        <>
          {!oneSided(change) && (
            <div className="segmented" role="group" aria-label="Diff layout">
              <button
                type="button"
                aria-pressed={layout === "split"}
                title="Show the old and new code next to each other"
                onClick={() => onLayoutChange("split")}
              >
                Side by side
              </button>
              <button
                type="button"
                aria-pressed={layout === "unified"}
                title="Show the old and new code in one column"
                onClick={() => onLayoutChange("unified")}
              >
                Inline
              </button>
            </div>
          )}
          {viewedTicks && (
            <label className={`viewed-toggle${change.viewed ? " checked" : ""}`}>
              <input
                type="checkbox"
                checked={change.viewed}
                disabled={readOnly}
                title="Mark this file as viewed, or as not viewed yet"
                onChange={(e) => onToggleViewed(path, e.target.checked)}
              />
              Viewed
            </label>
          )}
        </>
      )}
    </div>
  );
}

/** Both sides from the cache when every side the file needs is there, so a prefetched file shows at once. */
function cachedContent(reviewId: string, path: string, requests: ContentRequest[]): Loaded | null {
  const sides: Partial<Record<Side, FileContent>> = {};
  for (const request of requests) {
    const content = contentCache.peek(reviewId, path, request.side, request.blob);
    if (content === undefined) return null;
    sides[request.side] = content;
  }
  return { state: "ready", base: sides.base ?? null, head: sides.head ?? null };
}

/** `onLoadLargeDiff` is null once the developer chose to see a large diff. */
function viewFor(
  change: ReviewFile | null,
  loaded: Loaded,
  binary: boolean,
  /** The pictures of an image file, shown in place of "Binary file not shown". */
  image: ReactNode,
  onLoadLarge: () => void,
  onLoadLargeDiff: (() => void) | null,
): View {
  const message = (node: ReactNode): View => ({ kind: "message", node });
  const binaryView = message(image ?? <div className="pane-message">Binary file not shown.</div>);
  if (binary) return binaryView;
  if (loaded.state === "loading") return message(<div className="pane-message muted">Loading…</div>);
  if (loaded.state === "error") return message(<div className="pane-message error">{loaded.message}</div>);

  const sides = [loaded.base, loaded.head].filter((s): s is FileContent => s !== null);
  if (sides.some((s) => s.binary)) return binaryView;

  const held = sides.filter((s) => s.large && s.content === null);
  if (held.length > 0) {
    const size = Math.max(...held.map((s) => s.size));
    return message(
      <div className="pane-message">
        <p>This file is large ({formatSize(size)}) and is not loaded by default.</p>
        <button type="button" className="primary" title="Load and show this large file" onClick={onLoadLarge}>
          Load file
        </button>
      </div>,
    );
  }

  if (change === null) return { kind: "code", head: loaded.head?.content ?? "" };

  const base = loaded.base?.content ?? "";
  const head = loaded.head?.content ?? "";
  if (base === head) {
    return message(
      <div className="pane-message">
        {change.status === "renamed"
          ? "File renamed without changes."
          : change.status === "modified"
            ? "No content changes."
            : "Empty file."}
      </div>,
    );
  }
  const lines = Math.max(lineCount(base), lineCount(head));
  if (onLoadLargeDiff !== null && lines > largeDiffLines) {
    return message(
      <div className="pane-message">
        <p>Large diff ({lines.toLocaleString()} lines). It is not loaded by default, so the page stays fast.</p>
        <button type="button" className="primary" title="Load and show this large diff" onClick={onLoadLargeDiff}>
          Load diff
        </button>
      </div>,
    );
  }
  return { kind: "diff", base, head };
}
