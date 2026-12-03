import { describe, expect, it } from "vitest";
import type { Review, ReviewFile } from "../api/types";
import { resolveSelection } from "./selection";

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

const review = (...paths: string[]): Review => ({
  id: "abc",
  repoName: "app",
  repoRoot: "C:/dev/app",
  branch: "feature/x",
  base: "main",
  baseRef: "origin/main",
  mergeBase: "9f3c2a1",
  head: "47be001",
  baseStale: false,
  draftCount: 0,
  finished: null,
  closed: false,
  agentWaiting: false,
  pullRequest: null,
  uncommittedCount: 0,
  files: paths.map(file),
});

describe("resolveSelection", () => {
  it("opens the first changed file in tree order when nothing is selected", () => {
    expect(resolveSelection(null, null, review("README.md", "src/a.cs"), null)).toBe("src/a.cs");
  });

  it("keeps the open file while it is still changed", () => {
    expect(resolveSelection("src/b.cs", review("src/a.cs", "src/b.cs"), review("src/a.cs", "src/b.cs"), null)).toBe("src/b.cs");
  });

  it("moves to the first changed file when the open file is no longer changed", () => {
    expect(resolveSelection("src/b.cs", review("src/a.cs", "src/b.cs"), review("src/a.cs"), ["src/a.cs", "src/b.cs"])).toBe(
      "src/a.cs",
    );
  });

  it("keeps an unchanged file opened from the whole repo", () => {
    expect(resolveSelection("README.md", review("src/a.cs"), review("src/a.cs"), ["README.md", "src/a.cs"])).toBe("README.md");
  });

  it("reopens an unchanged file from the address on first load", () => {
    expect(resolveSelection("README.md", null, review("src/a.cs"), ["README.md", "src/a.cs"])).toBe("README.md");
  });

  it("falls back when the address names a file that does not exist", () => {
    expect(resolveSelection("gone.cs", null, review("src/a.cs"), ["src/a.cs"])).toBe("src/a.cs");
  });

  it("selects nothing for a review with no changes", () => {
    expect(resolveSelection(null, null, review(), [])).toBeNull();
  });
});
