// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ReviewFile } from "../api/types";
import { makeTree } from "../tree/tree";
import { FileTree } from "./FileTree";

const file = (path: string): ReviewFile => ({
  path,
  oldPath: null,
  status: "modified",
  binary: false,
  large: false,
  baseBlob: "b",
  headBlob: "h",
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
});

const files = Array.from({ length: 2000 }, (_, i) => file(`src/Module${i % 40}/File${String(i).padStart(4, "0")}.cs`));

function renderTree(selected: string | null = null, onToggleFolder = vi.fn(), onSelect = vi.fn()) {
  return render(
    <FileTree
      root={makeTree("changed", files, null, "")}
      mode="changed"
      selected={selected}
      collapsed={new Set()}
      commentCounts={new Map()}
      readOnly={false}
      onSelect={onSelect}
      onToggleFolder={onToggleFolder}
      onToggleViewed={vi.fn()}
    />,
  );
}

beforeEach(() => {
  Element.prototype.scrollTo = vi.fn();
});

afterEach(cleanup);

describe("a tree of 2,000 files", () => {
  it("renders only the rows near the view", () => {
    renderTree();

    expect(screen.getAllByRole("treeitem").length).toBeLessThan(100);
    expect(screen.getByRole("tree").querySelector<HTMLElement>(".tree-rows")!.style.height).toBe(`${(2000 + 41) * 26}px`);
  });

  it("scrolls to the selected file", () => {
    renderTree("src/Module9/File1969.cs");

    expect(Element.prototype.scrollTo).toHaveBeenCalled();
  });

  it("opens a file and toggles a folder from its row", () => {
    const onToggleFolder = vi.fn();
    const onSelect = vi.fn();
    renderTree(null, onToggleFolder, onSelect);

    fireEvent.click(screen.getByTitle("src"));
    fireEvent.click(screen.getByTitle("src/Module0/File0000.cs"));

    expect(onToggleFolder).toHaveBeenCalledWith("src");
    expect(onSelect).toHaveBeenCalledWith("src/Module0/File0000.cs");
  });
});

describe("uncommitted edits", () => {
  const renderSmallTree = (changes: ReviewFile[]) =>
    render(
      <FileTree
        root={makeTree("changed", changes, null, "")}
        mode="changed"
        selected={null}
        collapsed={new Set()}
        commentCounts={new Map()}
        readOnly={false}
        onSelect={vi.fn()}
        onToggleFolder={vi.fn()}
        onToggleViewed={vi.fn()}
      />,
    );

  it("marks the file and the folders that hold it", () => {
    renderSmallTree([{ ...file("src/a/One.cs"), uncommitted: true }, file("src/a/Two.cs"), file("lib/Three.cs")]);

    const fileRow = screen.getByTitle("src/a/One.cs");
    expect(fileRow.querySelector(".uncommitted-dot")?.getAttribute("title")).toBe("Has uncommitted edits");
    expect(screen.getByTitle("src/a/Two.cs").querySelector(".uncommitted-dot")).toBeNull();
    expect(screen.getByTitle("src/a").querySelector(".uncommitted-dot")?.getAttribute("title")).toBe("Has files with uncommitted edits");
    expect(screen.getByTitle("lib").querySelector(".uncommitted-dot")).toBeNull();
  });

  it("shows no marks for a server without the field", () => {
    renderSmallTree([file("src/a/One.cs"), file("lib/Three.cs")]);

    expect(document.querySelector(".uncommitted-dot")).toBeNull();
  });
});
