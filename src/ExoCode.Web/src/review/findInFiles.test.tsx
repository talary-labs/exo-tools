// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { contentCache } from "../api/contentCache";
import type { Review, ReviewFile } from "../api/types";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  setViewed: vi.fn(),
  setMode: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  refreshAzureDevOps: vi.fn(),
  search: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./DiffPane", () => ({
  DiffPane: ({ newPath }: { newPath: string }) => <div data-testid="diff">{newPath}</div>,
}));

class FakeEventSource {
  addEventListener() {}
  close() {}
}

const file = (path: string, overrides: Partial<ReviewFile> = {}): ReviewFile => ({
  path,
  oldPath: null,
  status: "modified",
  binary: false,
  large: false,
  baseBlob: `b-${path}`,
  headBlob: `h-${path}`,
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
  uncommitted: false,
  ...overrides,
});

const review = (): Review => ({
  id: "abc",
  repoName: "app",
  repoRoot: "C:/dev/app",
  branch: "feature/x",
  base: "main",
  baseRef: "origin/main",
  mergeBase: "9f3c2a1",
  head: "47be001",
  baseStale: false,
  uncommittedCount: 0,
  draftCount: 0,
  finished: null,
  closed: false,
  agentWaiting: false,
  pullRequest: null,
  mode: "committed",
  modeReason: null,
  workingTreeVersion: null,
  files: [file("docs/retry.md"), file("src/a.cs"), file("src/b.cs")],
});

const tree = () => within(document.querySelector<HTMLElement>(".sidebar")!);

const start = async () => {
  window.history.replaceState(null, "", "/reviews/abc");
  render(<ReviewPage reviewId="abc" />);
  await screen.findByRole("searchbox", { name: "Filter files" });
  await tree().findByText("a.cs");
  fireEvent.change(screen.getByRole("searchbox", { name: "Filter files" }), { target: { value: "Retry" } });
};

beforeEach(() => {
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockResolvedValue({ path: "", side: "head", binary: false, large: false, size: 1, content: "x" });
  api.search.mockResolvedValue({ files: [{ path: "src/b.cs", lines: 3 }, { path: "elsewhere/c.cs", lines: 1 }], truncated: false });
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("Find in files", () => {
  it("adds the files whose content holds the filter text to those whose path matches", async () => {
    await start();
    expect(tree().queryByText("b.cs")).toBeNull();

    fireEvent.click(screen.getByRole("checkbox", { name: "Find in files" }));

    expect(await tree().findByText("b.cs")).toBeTruthy();
    expect(tree().getByText("retry.md")).toBeTruthy();
    expect(tree().queryByText("a.cs")).toBeNull();
    expect(api.search).toHaveBeenCalledWith("abc", "Retry");
    expect(screen.getByRole("status", { name: "" }).textContent).toBe("2 files in the whole repo hold this text.");
  });

  it("searches nothing while it is off or the text is too short", async () => {
    await start();
    fireEvent.change(screen.getByRole("searchbox", { name: "Filter files" }), { target: { value: "R" } });

    fireEvent.click(screen.getByRole("checkbox", { name: "Find in files" }));

    expect(await screen.findByText("Type at least 2 characters to search the files.")).toBeTruthy();
    await new Promise((resolve) => setTimeout(resolve, 400));
    expect(api.search).not.toHaveBeenCalled();
  });
});
