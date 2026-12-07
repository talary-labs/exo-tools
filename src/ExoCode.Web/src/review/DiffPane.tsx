import { checkCurrentLineIsHidden, DiffModeEnum, DiffView, SplitSide, type DiffFile } from "@git-diff-view/react";
import { useCallback, useId, useLayoutEffect, useMemo, useReducer, useRef } from "react";
import type { Side, Thread } from "../api/types";
import { useComments, type LineData } from "../comments/CommentsContext";
import { highlightCss, highlightRows, type HighlightRow, type LinePoint } from "../comments/lineSelection";
import { LineExtras } from "../comments/ThreadView";
import { threadRange, type LineRange } from "../comments/threads";
import { useLineSelection } from "../comments/useLineSelection";
import { revealLines } from "../diff/reveal";
import { StickyScrollbars } from "../diff/StickyScrollbars";
import { useCentreSplit } from "../diff/useCentreSplit";
import { useWrapLines } from "../lib/useWrapLines";
import { useDiffFile, type BuiltDiff } from "../diff/useDiffFile";
import type { DiffLayout } from "../lib/prefs";
import type { ColorScheme } from "../lib/useColorScheme";
import { useStepsOf } from "../explanations/explanations";

interface DiffPaneProps {
  oldPath: string;
  newPath: string;
  oldContent: string;
  newContent: string;
  layout: DiffLayout;
  scheme: ColorScheme;
  /** Threads by `lineKey`, as placed for this file. */
  placed: Map<string, Thread[]>;
  highlights: LineRange[];
  /** The lines a pointer link highlights, when they are in this diff. */
  pointer: LineRange | null;
}

const toSplitSide = (side: Side) => (side === "base" ? SplitSide.old : SplitSide.new);
const fromSplitSide = (side: SplitSide): Side => (side === SplitSide.old ? "base" : "head");

type ExtendData = { oldFile: Record<string, { data: LineData }>; newFile: Record<string, { data: LineData }> };

export function DiffPane(props: DiffPaneProps) {
  const built = useDiffFile({
    oldPath: props.oldPath,
    newPath: props.newPath,
    oldContent: props.oldContent,
    newContent: props.newContent,
    theme: props.scheme,
  });
  // A live update keeps the previous diff on screen while the new one builds, so the scroll position holds.
  const lastBuilt = useRef<BuiltDiff | null>(null);
  if (built !== null) lastBuilt.current = built;
  const shown = built ?? lastBuilt.current;
  if (shown === null) return <div className="pane-message muted">Building the diff…</div>;
  return <BuiltDiffPane {...props} diffFile={shown.file} highlighted={shown.highlighted} />;
}

/** Every line of each range, for unfolding. */
const linesOf = (ranges: LineRange[]): LinePoint[] =>
  ranges.flatMap((r) => Array.from({ length: r.endLine - r.startLine + 1 }, (_, i) => ({ side: r.side, line: r.startLine + i })));

function BuiltDiffPane({
  newPath,
  layout,
  scheme,
  placed,
  highlights,
  pointer,
  diffFile,
  highlighted,
}: DiffPaneProps & { diffFile: DiffFile; highlighted: boolean }) {
  const [, rerender] = useReducer((n: number) => n + 1, 0);
  const comments = useComments();
  const [wrap] = useWrapLines();
  const scopeId = `diff-${useId().replace(/[^a-zA-Z0-9_-]/g, "")}`;

  const mode = layout === "split" ? "split" : "unified";
  const centreSplit = useCentreSplit();
  const tables = useRef<HTMLDivElement>(null);

  // A rebuilt diff of the same file stays fully expanded when the developer expanded it.
  const expandedAll = useRef(false);
  useMemo(() => {
    if (expandedAll.current) diffFile.onAllExpand(mode);
  }, [diffFile]);

  const expanded = mode === "split" ? diffFile.hasExpandSplitAll : diffFile.hasExpandUnifiedAll;

  const pendings = useMemo(() => comments.pendings.filter((p) => p.path === newPath), [comments.pendings, newPath]);
  const steps = useStepsOf(newPath);

  const extendData = useMemo(() => {
    const data: ExtendData = { oldFile: {}, newFile: {} };
    const put = (side: Side, line: number, threads: Thread[], extra: Partial<LineData>) => {
      const bucket = side === "base" ? data.oldFile : data.newFile;
      const current = bucket[line]?.data;
      bucket[line] = {
        data: {
          threads: [...(current?.threads ?? []), ...threads],
          newComments: [...(current?.newComments ?? []), ...(extra.newComments ?? [])],
          steps: [...(current?.steps ?? []), ...(extra.steps ?? [])],
        },
      };
    };
    for (const [key, threads] of placed) {
      const [side, line] = key.split(":") as [Side, string];
      put(side, Number(line), threads, {});
    }
    for (const placedStep of steps) put(placedStep.step.side, placedStep.step.endLine, [], { steps: [placedStep] });
    for (const pending of pendings) put(pending.side, pending.endLine, [], { newComments: [pending] });
    return data;
  }, [placed, pendings, steps]);

  const isShown = useCallback(
    (side: Side, line: number) => {
      const hidden = checkCurrentLineIsHidden(diffFile, line, toSplitSide(side));
      return !(mode === "split" ? hidden.split : hidden.unified);
    },
    [diffFile, mode],
  );

  const neededRanges = useMemo(() => {
    const ranges = [...placed.values()].flat().map(threadRange).filter((r): r is LineRange => r !== null);
    ranges.push(...pendings);
    ranges.push(...steps.map(({ step }) => ({ side: step.side, startLine: step.startLine, endLine: step.endLine })));
    if (pointer) ranges.push(pointer);
    return JSON.stringify(ranges);
  }, [placed, pendings, steps, pointer]);

  // A new diff or layout unfolds before its first render, so a long file with threads renders once.
  const neededRef = useRef(neededRanges);
  neededRef.current = neededRanges;
  useMemo(() => revealLines(diffFile, mode, linesOf(JSON.parse(neededRef.current) as LineRange[]), false), [diffFile, mode]);

  // Threads in folded context must be visible, so their lines are unfolded once they appear.
  useLayoutEffect(() => {
    if (revealLines(diffFile, mode, linesOf(JSON.parse(neededRanges) as LineRange[]))) rerender();
  }, [diffFile, mode, neededRanges]);

  const startComment = comments.startComment;
  const onSelect = useCallback(
    (range: LineRange) => startComment({ path: newPath, ...range }),
    [startComment, newPath],
  );
  const selection = useLineSelection(!comments.readOnly, isShown, onSelect);

  const onAddWidgetClick = useCallback(
    (lineNumber: number, side: SplitSide) => {
      if (comments.readOnly) return;
      const s = fromSplitSide(side);
      startComment({ path: newPath, side: s, startLine: lineNumber, endLine: lineNumber });
    },
    [comments.readOnly, startComment, newPath],
  );

  const renderExtendLine = useCallback(
    ({ data }: { data: LineData; diffFile: DiffFile; side: SplitSide; lineNumber: number; onUpdate: () => void }) => (
      <LineExtras data={data} />
    ),
    [],
  );

  const toggleExpand = () => {
    expandedAll.current = !expanded;
    if (expanded) diffFile.onAllCollapse(mode);
    else diffFile.onAllExpand(mode);
    rerender();
  };

  const selected = [
    ...(selection.selecting ? [selection.selecting] : []),
    ...pendings.map(({ side, startLine, endLine }) => ({ side, startLine, endLine })),
  ];
  const rowOf = (side: Side, line: number): HighlightRow | null => {
    const splitSide = toSplitSide(side);
    const index =
      mode === "split" ? diffFile.getSplitLineIndexByLineNumber(line, splitSide) : diffFile.getUnifiedLineIndexByLineNumber(line, splitSide);
    if (index < 0) return null;
    return { row: index + 1, side: mode === "split" ? (side === "base" ? "old" : "new") : null };
  };

  return (
    <div className={`diff${comments.readOnly ? "" : " commentable"}${wrap ? " wrap" : ""}`} id={scopeId} {...centreSplit}>
      {/* Later rules win: the lines being selected show over the pointed lines, which show over threads. */}
      <style>{highlightCss(scopeId, highlightRows(highlights, rowOf))}</style>
      <style>{highlightCss(scopeId, highlightRows(pointer ? [pointer] : [], rowOf), "pointer-highlight")}</style>
      <style>{highlightCss(scopeId, highlightRows(selected, rowOf))}</style>
      <div className="diff-tools">
        <span className="hint">Click a line number to comment; drag or shift-click for a range.</span>
        <span className="spacer" />
        <button
          type="button"
          className="link-button"
          title={expanded ? "Hide the unchanged lines around the changes" : "Show every line of the file, not only the changes"}
          onClick={toggleExpand}
        >
          {expanded ? "Collapse unchanged lines" : "Expand all lines"}
        </button>
      </div>
      <div ref={tables} onPointerDown={selection.onPointerDown} onPointerOver={selection.onPointerOver}>
        {/* The GitLab split draws the expand buttons on both sides, so they are seen whichever side is read. */}
        <DiffView<LineData>
          diffFile={diffFile}
          diffViewMode={layout === "split" ? DiffModeEnum.SplitGitLab : DiffModeEnum.Unified}
          diffViewTheme={scheme}
          diffViewHighlight={highlighted}
          diffViewWrap={wrap}
          diffViewFontSize={12}
          diffViewAddWidget={!comments.readOnly}
          onAddWidgetClick={onAddWidgetClick}
          extendData={extendData}
          renderExtendLine={renderExtendLine}
        />
      </div>
      <StickyScrollbars diff={tables} />
    </div>
  );
}
