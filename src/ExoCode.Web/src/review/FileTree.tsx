import { observeElementRect, useVirtualizer } from "@tanstack/react-virtual";
import { useEffect, useMemo, useRef, type ReactNode } from "react";
import type { FileStatus } from "../api/types";
import type { FileCommentCount } from "../comments/threads";
import { plural } from "../lib/format";
import { flattenTree, type FileNode, type FolderNode, type TreeMode, type TreeRow } from "../tree/tree";
import { AgentIcon, CommentIcon, FileDiffIcon, PersonIcon } from "./icons";

interface FileTreeProps {
  root: FolderNode;
  mode: TreeMode;
  selected: string | null;
  /** Null while filtering, so every match stays visible. */
  collapsed: Set<string> | null;
  commentCounts: Map<string, FileCommentCount>;
  readOnly: boolean;
  onSelect: (path: string) => void;
  onToggleFolder: (path: string) => void;
  onToggleViewed: (path: string, viewed: boolean) => void;
  /** The All changes node at the top of the tree; left out when undefined. */
  allChanges?: { selected: boolean; onSelect: () => void };
}

type Row = TreeRow | { kind: "all" };

/** Matches the `.tree-row` height in styles.css. */
export const treeRowHeight = 26;


/** A tree marker: the tooltip shows its text and screen readers read it. */
function Marker({ className, label, children }: { className: string; label: string; children?: ReactNode }) {
  return (
    <span className={className} title={label}>
      {children}
      <span className="visually-hidden">{label}</span>
    </span>
  );
}

function CountMarker({ className, count, label, icon }: { className: string; count: number; label: string; icon: ReactNode }) {
  return (
    <Marker className={`thread-count ${className}`} label={label}>
      {icon}
      <span aria-hidden>{count}</span>
    </Marker>
  );
}

function CommentMarkers({ count }: { count: FileCommentCount | undefined }) {
  if (count === undefined) return null;
  return (
    <>
      {count.hasUnsaved && <Marker className="unsaved-marker" label="Has an unsaved comment" />}
      {count.hasDrafts && <Marker className="draft-marker" label="Has draft comments" />}
      {count.agentItems > 0 && (
        <CountMarker
          className="agent-count"
          count={count.agentItems}
          label={plural(count.agentItems, "agent explanation step or reply", "agent explanation steps and replies")}
          icon={<AgentIcon />}
        />
      )}
      {count.openThreads > 0 && (
        <CountMarker
          className="own-count"
          count={count.openThreads}
          label={plural(count.openThreads, "open thread of yours", "open threads of yours")}
          icon={<PersonIcon />}
        />
      )}
      {count.prThreads > 0 && (
        <CountMarker
          className="pr-count"
          count={count.prThreads}
          label={plural(count.prThreads, "open pull request comment", "open pull request comments")}
          icon={<CommentIcon />}
        />
      )}
    </>
  );
}

const badge: Record<FileStatus, { letter: string; label: string }> = {
  added: { letter: "A", label: "Added" },
  modified: { letter: "M", label: "Modified" },
  deleted: { letter: "D", label: "Deleted" },
  renamed: { letter: "R", label: "Renamed" },
};

export function StatusBadge({ status }: { status: FileStatus }) {
  return (
    <span className={`badge badge-${status}`} title={badge[status].label}>
      {badge[status].letter}
    </span>
  );
}

const uncommittedTitle = { file: "Has uncommitted edits", folder: "Has files with uncommitted edits" };

function UncommittedDot({ kind }: { kind: keyof typeof uncommittedTitle }) {
  return <Marker className="uncommitted-dot" label={uncommittedTitle[kind]} />;
}

/** Measures the scroll element, assuming a usual sidebar height where layout reports none, as in tests. */
const observeTreeRect: typeof observeElementRect = (instance, callback) =>
  observeElementRect(instance, (rect) => callback(rect.height > 0 ? rect : { width: rect.width, height: 800 }));

export function FileTree(props: FileTreeProps) {
  const { root, collapsed, selected, allChanges } = props;
  const withAll = allChanges !== undefined;
  const rows = useMemo<Row[]>(() => [...(withAll ? [{ kind: "all" as const }] : []), ...flattenTree(root, collapsed)], [withAll, root, collapsed]);
  const scroller = useRef<HTMLDivElement>(null);
  const virtualizer = useVirtualizer({
    count: rows.length,
    getScrollElement: () => scroller.current,
    estimateSize: () => treeRowHeight,
    overscan: 12,
    observeElementRect: observeTreeRect,
    getItemKey: (index) => rowKey(rows[index]!),
  });

  const selectedIndex =
    allChanges?.selected === true ? 0 : selected === null ? -1 : rows.findIndex((r) => r.kind === "file" && r.node.path === selected);
  useEffect(() => {
    if (selectedIndex >= 0) virtualizer.scrollToIndex(selectedIndex, { align: "auto" });
  }, [selectedIndex, virtualizer]);

  if (root.children.length === 0) {
    return <div className="tree-empty">No files match.</div>;
  }
  return (
    <div className="tree" ref={scroller} role="tree" aria-label="Files">
      <div className="tree-rows" style={{ height: virtualizer.getTotalSize() }}>
        {virtualizer.getVirtualItems().map((item) => {
          const row = rows[item.index]!;
          return (
            <div
              key={item.key}
              className="tree-row"
              style={{ transform: `translateY(${item.start}px)` }}
              role="treeitem"
              aria-level={row.kind === "all" ? 1 : row.depth + 1}
              aria-expanded={row.kind === "folder" ? row.open : undefined}
              aria-selected={row.kind === "all" ? allChanges!.selected : row.kind === "file" ? row.node.path === selected : undefined}
            >
              {row.kind === "all" ? (
                <AllChanges {...allChanges!} />
              ) : row.kind === "folder" ? (
                <Folder {...props} folder={row.node} depth={row.depth} open={row.open} />
              ) : (
                <File {...props} file={row.node} depth={row.depth} />
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}

const rowKey = (row: Row) => (row.kind === "all" ? "all" : `${row.kind}:${row.node.path}`);

const indent = (depth: number) => ({ paddingLeft: `${8 + depth * 14}px` });

function AllChanges({ selected, onSelect }: { selected: boolean; onSelect: () => void }) {
  return (
    <button
      type="button"
      className={`row all-changes-row${selected ? " selected" : ""}`}
      style={indent(0)}
      onClick={onSelect}
      title="Every changed file's diff, one after the other"
    >
      <FileDiffIcon />
      <span className="name">All changes</span>
    </button>
  );
}

function Folder(props: FileTreeProps & { folder: FolderNode; depth: number; open: boolean }) {
  const { folder, depth, open, mode, onToggleFolder } = props;
  const hasChanges = folder.changedCount > 0;
  const done = hasChanges && folder.viewedCount === folder.changedCount;

  return (
    <button
      type="button"
      className={`row folder-row${mode === "repo" && hasChanges ? " has-changes" : ""}`}
      style={indent(depth)}
      onClick={() => onToggleFolder(folder.path)}
      title={folder.path}
    >
      <span className={`chevron${open ? " open" : ""}`} aria-hidden>
        ▸
      </span>
      <span className="folder-icon" aria-hidden />
      <span className="name">{folder.name}</span>
      {folder.uncommitted && <UncommittedDot kind="folder" />}
      {hasChanges && (
        <span className={`count${done ? " done" : ""}`} title={`${folder.viewedCount} of ${folder.changedCount} changed files viewed`}>
          {folder.viewedCount}/{folder.changedCount}
        </span>
      )}
    </button>
  );
}

function File(props: FileTreeProps & { file: FileNode; depth: number }) {
  const { file, depth, selected, mode, commentCounts, readOnly, onSelect, onToggleViewed } = props;
  const isSelected = file.path === selected;
  const change = file.change;
  const classes = ["row", "file-row"];
  if (isSelected) classes.push("selected");
  if (change) classes.push("changed", `status-${change.status}`);
  else if (mode === "repo") classes.push("unchanged");
  if (change?.viewed) classes.push("viewed");

  return (
    <div className={classes.join(" ")} style={indent(depth)} onClick={() => onSelect(file.path)} title={file.path}>
      <span className="chevron-space" aria-hidden />
      {change ? (
        <input
          type="checkbox"
          className="viewed-tick"
          checked={change.viewed}
          disabled={readOnly}
          aria-label={`Viewed ${file.path}`}
          title="Mark this file as viewed, or as not viewed yet"
          onClick={(e) => e.stopPropagation()}
          onChange={(e) => onToggleViewed(file.path, e.target.checked)}
        />
      ) : (
        <span className="file-icon" aria-hidden />
      )}
      <span className="name">{file.name}</span>
      <CommentMarkers count={commentCounts.get(file.path)} />
      {change?.uncommitted && <UncommittedDot kind="file" />}
      {change && <StatusBadge status={change.status} />}
    </div>
  );
}
