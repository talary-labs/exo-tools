// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { contentCache } from "../api/contentCache";
import { loadWrapLines } from "../lib/prefs";
import type { Review, ReviewFile, Side } from "../api/types";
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
  DiffPane: ({ newPath }: { newPath: string }) => <div data-testid="diff">{newPath}</div>,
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
  files: [file("docs/guide.md"), file("src/a.cs")],
});

beforeEach(() => {
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `# ${side} title\n\nSome **bold** text.` }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("the Wrap control", () => {
  const wrapButton = () => screen.getByRole("button", { name: "Wrap" });

  it("is off at first, and is remembered and shared by every file once turned on", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=src%2Fa.cs");
    const page = render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");
    expect(wrapButton().getAttribute("aria-pressed")).toBe("false");

    fireEvent.click(wrapButton());

    expect(wrapButton().getAttribute("aria-pressed")).toBe("true");
    expect(loadWrapLines()).toBe(true);

    page.unmount();
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");
    expect(wrapButton().getAttribute("aria-pressed")).toBe("true");

    fireEvent.click(wrapButton());

    expect(wrapButton().getAttribute("aria-pressed")).toBe("false");
    expect(loadWrapLines()).toBe(false);
  });

  it("is not offered while a file shows as a preview", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");

    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    expect(screen.queryByRole("button", { name: "Wrap" })).toBeNull();
  });
});
