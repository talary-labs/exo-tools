// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { contentCache } from "../api/contentCache";
import type { Review, ReviewFile, Side } from "../api/types";
import { useComments } from "../comments/CommentsContext";
import { LineExtras } from "../comments/ThreadView";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  getExplanations: vi.fn(),
  createThread: vi.fn(),
  setViewed: vi.fn(),
  setMode: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  refreshAzureDevOps: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));

/** Stands in for the diff: its path, a control that starts a comment on line 2, and the new comment's editor. */
vi.mock("./DiffPane", () => ({
  DiffPane: ({ newPath }: { newPath: string }) => {
    const comments = useComments();
    const editing = comments.pending?.path === newPath;
    return (
      <div data-testid="diff">
        {newPath}
        <button type="button" onClick={() => comments.startComment({ path: newPath, side: "head", startLine: 2, endLine: 2 })}>
          Comment on line 2
        </button>
        {editing && <LineExtras data={{ threads: [], newComments: comments.pendings.filter((p) => p.path === newPath), steps: [] }} />}
      </div>
    );
  },
}));

class FakeEventSource {
  addEventListener() {}
  close() {}
}

/** Lets a test say which files are near the screen. */
class FakeIntersectionObserver {
  static last: FakeIntersectionObserver | null = null;
  readonly targets = new Set<Element>();
  constructor(private readonly callback: IntersectionObserverCallback) {
    FakeIntersectionObserver.last = this;
  }
  observe(target: Element) {
    this.targets.add(target);
  }
  unobserve(target: Element) {
    this.targets.delete(target);
  }
  disconnect() {
    this.targets.clear();
  }
  /** Reports the files at these paths as near the screen and every other file as far from it. */
  near(paths: string[]) {
    const entries = [...this.targets].map(
      (target) =>
        ({
          target,
          isIntersecting: paths.includes((target as HTMLElement).dataset.path!),
          boundingClientRect: { height: 300 },
        }) as unknown as IntersectionObserverEntry,
    );
    this.callback(entries, this as unknown as IntersectionObserver);
  }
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

const review = (files: ReviewFile[]): Review => ({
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
  files,
});

beforeEach(() => {
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("IntersectionObserver", FakeIntersectionObserver);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review([file("src/b.cs"), file("docs/x.md"), file("src/a.cs")]));
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getExplanations.mockResolvedValue({ explanations: [] });
  api.createThread.mockResolvedValue({});
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `${side} line 1\n${side} line 2\n` }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const sections = () => screen.getAllByRole("region").filter((r) => r.classList.contains("all-changes-file"));
const observer = () => FakeIntersectionObserver.last!;

async function openAllChanges(address = "/reviews/abc?file=src%2Fb.cs") {
  window.history.replaceState(null, "", address);
  render(<ReviewPage reviewId="abc" />);
  if (!address.includes("view=all")) {
    await screen.findByTestId("diff");
    fireEvent.click(screen.getByRole("button", { name: "All changes" }));
  }
  await waitFor(() => expect(sections().length).toBeGreaterThan(0));
}

describe("the All changes view", () => {
  it("shows every changed file one after the other in tree order, each under its own header", async () => {
    await openAllChanges();

    await act(async () => observer().near(["docs/x.md", "src/a.cs", "src/b.cs"]));

    expect(sections().map((s) => s.getAttribute("aria-label"))).toEqual(["docs/x.md", "src/a.cs", "src/b.cs"]);
    await waitFor(() => expect(screen.getAllByTestId("diff").map((d) => d.firstChild?.textContent)).toEqual(["docs/x.md", "src/a.cs", "src/b.cs"]));
    expect(within(sections()[1]!).getByLabelText("Viewed")).toBeTruthy();
    expect(new URLSearchParams(window.location.search).get("view")).toBe("all");
    expect(screen.getByRole("treeitem", { selected: true }).textContent).toContain("All changes");
  });

  it("loads only the files near the screen", async () => {
    await openAllChanges();

    await act(async () => observer().near(["docs/x.md"]));

    await screen.findByTestId("diff");
    expect(screen.getAllByTestId("diff")).toHaveLength(1);
    expect(api.getContent.mock.calls.map((call) => call[1])).not.toContain("src/a.cs");

    await act(async () => observer().near(["src/a.cs"]));

    await waitFor(() => expect(screen.getAllByTestId("diff").map((d) => d.firstChild?.textContent)).toEqual(["src/a.cs"]));
  });

  it("saves a comment on the file and line it was written on", async () => {
    await openAllChanges();
    await act(async () => observer().near(["docs/x.md", "src/a.cs", "src/b.cs"]));
    await waitFor(() => expect(screen.getAllByTestId("diff")).toHaveLength(3));

    fireEvent.click(within(sections()[1]!).getByRole("button", { name: "Comment on line 2" }));
    fireEvent.change(within(sections()[1]!).getByRole("textbox"), { target: { value: "Rename this" } });
    await act(async () => fireEvent.click(within(sections()[1]!).getByRole("button", { name: "Save draft" })));

    expect(api.createThread).toHaveBeenCalledWith("abc", expect.objectContaining({ file: "src/a.cs", side: "head", startLine: 2, endLine: 2 }));
  });

  it("shows only the file picked in the tree", async () => {
    await openAllChanges();

    fireEvent.click(screen.getByTitle("src/b.cs"));

    await waitFor(() => expect(screen.getAllByTestId("diff").map((d) => d.firstChild?.textContent)).toEqual(["src/b.cs"]));
    expect(screen.queryByRole("region", { name: "src/a.cs" })).toBeNull();
    expect(new URLSearchParams(window.location.search).get("file")).toBe("src/b.cs");
    expect(new URLSearchParams(window.location.search).get("view")).toBeNull();
  });

  it("opens again from the address after a reload", async () => {
    await openAllChanges("/reviews/abc?view=all");

    expect(sections()).toHaveLength(3);
    expect(screen.getByRole("treeitem", { selected: true }).textContent).toContain("All changes");
  });

  it("stays light with 400 files, drawing only those near the screen", async () => {
    const many = Array.from({ length: 400 }, (_, i) => file(`src/f${String(i).padStart(3, "0")}.cs`));
    api.getReview.mockResolvedValue(review(many));
    await openAllChanges("/reviews/abc?view=all");

    await act(async () => observer().near(["src/f000.cs", "src/f001.cs"]));

    expect(sections()).toHaveLength(400);
    await waitFor(() => expect(screen.getAllByTestId("diff")).toHaveLength(2));
    expect(new Set(api.getContent.mock.calls.map((call) => call[1]))).toEqual(new Set(["src/f000.cs", "src/f001.cs"]));
  });
});

describe("a large diff", () => {
  it("waits for Load diff before drawing the diff, and stays loaded when the file opens again", async () => {
    const big = Array.from({ length: 2500 }, (_, i) => `line ${i}`).join("\n");
    api.getReview.mockResolvedValue(review([file("src/big.cs"), file("src/a.cs")]));
    api.getContent.mockImplementation((_: string, path: string, side: Side) =>
      Promise.resolve({ path, side, binary: false, large: false, size: 10, content: path === "src/big.cs" ? `${side}\n${big}` : `${side}\n` }),
    );
    window.history.replaceState(null, "", "/reviews/abc?file=src%2Fbig.cs");
    render(<ReviewPage reviewId="abc" />);

    await screen.findByText(/Large diff \(2,501 lines\)/);
    expect(screen.queryByTestId("diff")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Load diff" }));
    expect((await screen.findByTestId("diff")).textContent).toContain("src/big.cs");

    fireEvent.click(screen.getByTitle("src/a.cs"));
    await waitFor(() => expect(screen.getByTestId("diff").textContent).toContain("src/a.cs"));
    fireEvent.click(screen.getByTitle("src/big.cs"));
    await waitFor(() => expect(screen.getByTestId("diff").textContent).toContain("src/big.cs"));
  });
});
