// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { contentCache } from "../api/contentCache";
import type { FileStatus, Review, ReviewFile, Side } from "../api/types";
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
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./DiffPane", () => ({
  DiffPane: ({ layout }: { layout: string }) => <div data-testid="diff" data-layout={layout} />,
}));

class FakeEventSource {
  addEventListener() {}
  close() {}
}

const file = (path: string, status: FileStatus): ReviewFile => ({
  path,
  oldPath: null,
  status,
  binary: false,
  large: false,
  baseBlob: status === "added" ? null : `b-${path}`,
  headBlob: status === "deleted" ? null : `h-${path}`,
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
  uncommitted: false,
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
  files: [file("src/new.cs", "added"), file("src/old.cs", "deleted"), file("src/a.cs", "modified")],
});

beforeEach(() => {
  contentCache.clear();
  window.localStorage.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `${side} line\n` }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("a file with lines on one side only", () => {
  it.each(["src/new.cs", "src/old.cs"])("shows %s inline with no layout choice", async (path) => {
    window.history.replaceState(null, "", `/reviews/abc?file=${encodeURIComponent(path)}`);
    render(<ReviewPage reviewId="abc" />);

    expect((await screen.findByTestId("diff")).dataset.layout).toBe("unified");
    expect(screen.queryByRole("group", { name: "Diff layout" })).toBeNull();
  });

  it("leaves a changed file in the layout the developer chose", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=src%2Fa.cs");
    render(<ReviewPage reviewId="abc" />);

    await screen.findByTestId("diff");
    expect(screen.getByRole("group", { name: "Diff layout" })).toBeTruthy();
  });
});
