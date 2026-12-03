import type { ReactNode } from "react";
import { CommentIcon, KeyboardIcon, SearchIcon, SidebarIcon } from "./icons";
import { minSearchLength, type ContentSearch } from "./useContentSearch";
import { Splitter } from "./Splitter";
import type { useSidebarLayout } from "./useSidebarLayout";

interface SidebarProps {
  layout: ReturnType<typeof useSidebarLayout>;
  filter: string;
  onFilterChange: (filter: string) => void;
  commentedOnly: boolean;
  onCommentedOnlyChange: (commentedOnly: boolean) => void;
  findInFiles: boolean;
  onFindInFilesChange: (findInFiles: boolean) => void;
  contentSearch: ContentSearch;
  onShowHelp: () => void;
  /** The file tree. */
  children: ReactNode;
}

export const filterHint =
  "Type any part of a path, in any case. Or type the capitals of a file name, as in JetBrains Go to File: CH finds CreateOrderHandler.cs and RefundCreatedHandler.cs.";

export const commentedOnlyHint =
  "Show only files with active comments: open threads of yours or the agent's, explanation steps, open pull request comments, drafts and unsaved comments. Resolved and closed comments are left out.";

export const findInFilesHint =
  "Also show the files whose content holds the filter text, in any case, as the branch or working tree has them.";

/** The file list with its filter, or the strip that shows it again, and the splitter that resizes it. */
export function Sidebar({
  layout,
  filter,
  onFilterChange,
  commentedOnly,
  onCommentedOnlyChange,
  findInFiles,
  onFindInFilesChange,
  contentSearch,
  onShowHelp,
  children,
}: SidebarProps) {
  const status = searchStatus(findInFiles, filter, contentSearch);
  return (
    <>
      {layout.hidden && (
        <div className="sidebar-hidden">
          <button
            type="button"
            className="icon-button"
            aria-label="Show file list"
            title="Show file list"
            onClick={() => layout.toggle(false)}
          >
            <SidebarIcon hide={false} />
          </button>
        </div>
      )}
      <aside className="sidebar" style={{ width: layout.width }} hidden={layout.hidden}>
        <div className="sidebar-tools">
          <div className="sidebar-top">
            <input
              className="filter"
              type="search"
              placeholder="Filter files"
              aria-label="Filter files"
              title={filterHint}
              value={filter}
              onChange={(e) => onFilterChange(e.target.value)}
            />
            <button
              type="button"
              className="icon-button"
              aria-label="Hide file list"
              title="Hide file list"
              onClick={() => layout.toggle(true)}
            >
              <SidebarIcon hide />
            </button>
          </div>
          <div className="sidebar-options">
            <label className="commented-only" title={commentedOnlyHint}>
              <input type="checkbox" title={commentedOnlyHint} checked={commentedOnly} onChange={(e) => onCommentedOnlyChange(e.target.checked)} />
              <CommentIcon />
              Comments
            </label>
            <label className="commented-only" title={findInFilesHint}>
              <input type="checkbox" title={findInFilesHint} checked={findInFiles} onChange={(e) => onFindInFilesChange(e.target.checked)} />
              <SearchIcon />
              Find in files
            </label>
            <span className="spacer" />
            <button
              type="button"
              className="icon-button"
              aria-label="Keyboard shortcuts"
              title="Show the keyboard shortcuts (?)"
              onClick={onShowHelp}
            >
              <KeyboardIcon />
            </button>
          </div>
          {status && (
            <p className={`search-status${contentSearch.state === "error" ? " error" : ""}`} role="status">
              {status}
            </p>
          )}
        </div>
        {children}
      </aside>
      {!layout.hidden && <Splitter width={layout.width} onResize={layout.resize} onCommit={layout.save} onReset={layout.reset} />}
    </>
  );
}

/** What the content search is doing, under the filter; null when there is nothing to say. */
function searchStatus(findInFiles: boolean, filter: string, search: ContentSearch): string | null {
  if (!findInFiles || filter.trim() === "") return null;
  switch (search.state) {
    case "off":
      return `Type at least ${minSearchLength} characters to search the files.`;
    case "searching":
      return "Searching the files…";
    case "error":
      return `Could not search the files. ${search.message}`;
    case "done": {
      const count = search.lines.size;
      const files = `${count === 0 ? "No" : count.toLocaleString()} file${count === 1 ? "" : "s"}`;
      return search.truncated ? `${files} hold this text; only the first ${count.toLocaleString()} are shown.` : `${files} in the whole repo hold this text.`;
    }
  }
}
