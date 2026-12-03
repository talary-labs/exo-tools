import { useEffect, useRef, useState } from "react";
import type { ReviewFile, Thread } from "../api/types";
import type { DiffLayout } from "../lib/prefs";
import type { ColorScheme } from "../lib/useColorScheme";
import { FilePane } from "./FilePane";
import { isImage } from "./ImageCompare";
import { StatusBadge } from "./FileTree";

interface AllChangesPaneProps {
  reviewId: string;
  /** The changed files in tree order. */
  files: ReviewFile[];
  layout: DiffLayout;
  scheme: ColorScheme;
  refreshToken: number;
  threads: Thread[];
  readOnly: boolean;
  onLayoutChange: (layout: DiffLayout) => void;
  onToggleViewed: (path: string, viewed: boolean) => void;
  viewedTicks?: boolean;
  /** Shown when there are no files. */
  emptyText?: string;
}

/** How far outside the screen a file starts loading, and how far it must go before it is let go. */
const nearMargin = "1500px 0px";

/** The height of a file not yet shown, until it is measured. */
const estimatedHeight = (file: ReviewFile) => (file.binary ? (isImage(file.path) ? 360 : 80) : 480);

/** Every changed file's diff one after the other; only files near the screen are loaded and drawn. */
export function AllChangesPane({ files, emptyText = "This branch has no changes.", ...props }: AllChangesPaneProps) {
  const scroller = useRef<HTMLDivElement>(null);
  const heights = useRef(new Map<string, number>());
  const [near, setNear] = useState<ReadonlySet<string>>(() => new Set());

  // Built again for each file list, so it watches the sections and the scroll box that list rendered.
  useEffect(() => {
    if (scroller.current === null) return;
    const io = new IntersectionObserver(
      (entries) =>
        setNear((current) => {
          let next: Set<string> | null = null;
          for (const entry of entries) {
            const path = (entry.target as HTMLElement).dataset.path!;
            if (entry.isIntersecting === current.has(path)) continue;
            next ??= new Set(current);
            if (entry.isIntersecting) {
              next.add(path);
            } else {
              // The placeholder keeps the drawn height, so letting a file go does not move the page.
              heights.current.set(path, (entry.target as HTMLElement).clientHeight);
              next.delete(path);
            }
          }
          return next ?? current;
        }),
      { root: scroller.current, rootMargin: nearMargin },
    );
    for (const section of scroller.current.querySelectorAll(".all-changes-file")) io.observe(section);
    return () => io.disconnect();
  }, [files]);

  if (files.length === 0) return <div className="pane-message">{emptyText}</div>;
  return (
    <div className="all-changes" ref={scroller}>
      {files.map((file) => (
        <section key={file.path} className="all-changes-file" data-path={file.path} aria-label={file.path}>
          {near.has(file.path) ? (
            <FilePane {...props} path={file.path} change={file} />
          ) : (
            <div className="all-changes-placeholder" style={{ height: heights.current.get(file.path) ?? estimatedHeight(file) }}>
              <div className="file-header">
                <StatusBadge status={file.status} />
                <span className="file-path">{file.path}</span>
              </div>
            </div>
          )}
        </section>
      ))}
    </div>
  );
}
