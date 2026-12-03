// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { contentCache } from "../api/contentCache";
import type { Review, ReviewFile, Side } from "../api/types";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  setViewed: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  refreshAzureDevOps: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./DiffPane", () => ({
  DiffPane: ({ newPath, newContent }: { newPath: string; newContent: string }) => <div data-testid="diff">{`${newPath}: ${newContent}`}</div>,
}));

class FakeEventSource {
  addEventListener() {}
  close() {}
}

const file = (path: string): ReviewFile => ({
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
});

const review: Review = {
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
  files: [file("src/a.cs"), file("src/b.cs"), file("src/c.cs")],
};

const requestedPaths = () => api.getContent.mock.calls.map((call) => call[1] as string);

beforeEach(() => {
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  vi.stubGlobal("requestIdleCallback", (work: () => void) => window.setTimeout(work, 0));
  vi.stubGlobal("cancelIdleCallback", (handle: number) => window.clearTimeout(handle));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review);
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `${side} of ${path}` }),
  );
  window.history.replaceState(null, "", "/reviews/abc");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("loading file content", () => {
  it("loads only the open file, then the next one in the background", async () => {
    render(<ReviewPage reviewId="abc" />);

    await screen.findByText("src/a.cs: head of src/a.cs");
    await waitFor(() => expect(requestedPaths()).toEqual(["src/a.cs", "src/a.cs", "src/b.cs", "src/b.cs"]));
  });

  it("shows the prefetched next file on j without a request or a loading state", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/a.cs: head of src/a.cs");
    await waitFor(() => expect(requestedPaths()).toContain("src/b.cs"));
    await act(async () => {});
    const before = requestedPaths().filter((p) => p === "src/b.cs").length;

    act(() => {
      fireEvent.keyDown(window, { key: "j" });
    });

    expect(screen.getByTestId("diff").textContent).toBe("src/b.cs: head of src/b.cs");
    expect(screen.queryByText("Loading…")).toBeNull();
    expect(requestedPaths().filter((p) => p === "src/b.cs")).toHaveLength(before);
  });
});
