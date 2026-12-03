// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "../api/client";
import { contentCache } from "../api/contentCache";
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
vi.mock("./DiffPane", async () => {
  const { useComments } = await import("../comments/CommentsContext");
  return {
    DiffPane: ({ newPath, newContent }: { newPath: string; newContent: string }) => {
      const comments = useComments();
      const pending = comments.pending;
      return (
        <div>
          <div data-testid="diff">{`${newPath}: ${newContent}`}</div>
          <button type="button" onClick={() => comments.startComment({ path: newPath, side: "head", startLine: 2, endLine: 4 })}>
            Select lines
          </button>
          <div data-testid="selection">{pending ? `${pending.path}:${pending.startLine}-${pending.endLine}` : "none"}</div>
        </div>
      );
    },
  };
});

class FakeEventSource {
  static last: FakeEventSource | null = null;
  private listeners = new Map<string, ((event: MessageEvent<string>) => void)[]>();
  constructor(readonly url: string) {
    FakeEventSource.last = this;
  }
  addEventListener(type: string, listener: (event: MessageEvent<string>) => void) {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }
  close() {}
  emit(type: string, data: object = {}) {
    for (const listener of this.listeners.get(type) ?? []) listener(new MessageEvent(type, { data: JSON.stringify(data) }));
  }
}

const file = (path: string, headBlob = `h-${path}`, uncommitted = false): ReviewFile => ({
  path,
  oldPath: null,
  status: "modified",
  binary: false,
  large: false,
  baseBlob: `b-${path}`,
  headBlob,
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
  uncommitted,
});

const review = (overrides: Partial<Review> = {}): Review => ({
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
  mode: "workingTree",
  modeReason: null,
  workingTreeVersion: "v1",
  files: [file("src/a.cs"), file("src/b.cs")],
  ...overrides,
});

/** Content named after its blob, so a refetch shows on screen. */
const blobs = new Map<string, string>();

beforeEach(() => {
  contentCache.clear();
  blobs.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.setMode.mockResolvedValue(undefined);
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `${side} of ${path} ${blobs.get(path) ?? "v1"}` }),
  );
  window.history.replaceState(null, "", "/reviews/abc?file=src%2Fb.cs");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const events = () => FakeEventSource.last!;
const treeRow = (path: string) => within(screen.getByRole("tree")).getByTitle(path);
const fileBody = () => document.querySelector<HTMLElement>(".file-pane .file-body")!;

describe("a working tree save", () => {
  it("keeps the open file, its scroll position and the line selection, and shows the new content", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");
    fireEvent.click(screen.getByRole("button", { name: "Select lines" }));
    fileBody().scrollTop = 480;

    blobs.set("src/b.cs", "v2");
    api.getReview.mockResolvedValue(review({ workingTreeVersion: "v2", files: [file("src/a.cs"), file("src/b.cs", "w-b2", true)] }));
    await act(async () => events().emit("review-updated", { reviewId: "abc", head: "47be001" }));

    await screen.findByText("src/b.cs: head of src/b.cs v2");
    expect(screen.queryByText("Loading…")).toBeNull();
    expect(fileBody().scrollTop).toBe(480);
    expect(screen.getByTestId("selection").textContent).toBe("src/b.cs:2-4");
    expect(window.location.search).toBe("?file=src%2Fb.cs");
    expect(treeRow("src/b.cs").querySelector(".uncommitted-dot")).toBeTruthy();
  });

  it("does not refetch the open file when its blob is the same", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");
    const before = api.getContent.mock.calls.filter((call) => call[1] === "src/b.cs").length;

    api.getReview.mockResolvedValue(review({ workingTreeVersion: "v2", files: [file("src/a.cs", "w-a2", true), file("src/b.cs")] }));
    await act(async () => events().emit("review-updated", { reviewId: "abc", head: "47be001" }));

    await waitFor(() => expect(treeRow("src/a.cs").querySelector(".uncommitted-dot")).toBeTruthy());
    expect(api.getContent.mock.calls.filter((call) => call[1] === "src/b.cs")).toHaveLength(before);
  });

  it("shows the first changed file when the open one is no longer changed", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");

    api.getReview.mockResolvedValue(review({ workingTreeVersion: "v2", files: [file("src/a.cs")] }));
    await act(async () => events().emit("review-updated", { reviewId: "abc", head: "47be001" }));

    await screen.findByText("src/a.cs: head of src/a.cs v1");
  });
});

describe("switching the code shown", () => {
  it("puts the mode and reloads the review", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");
    api.getReview.mockClear();
    api.getReview.mockResolvedValue(review({ mode: "committed", workingTreeVersion: null }));

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Committed" })));

    expect(api.setMode).toHaveBeenCalledExactlyOnceWith("abc", "committed");
    expect(api.getReview).toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Committed" }).getAttribute("aria-pressed")).toBe("true");
  });

  it("goes back and shows the reason when the server refuses", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");
    api.setMode.mockRejectedValue(new ApiError(409, "The branch is not checked out.", "branch-not-checked-out"));
    api.getReview.mockResolvedValue(review({ mode: "committed", modeReason: "branch-not-checked-out", workingTreeVersion: null }));

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Committed" })));

    await screen.findByText("Branch is not checked out, so only committed code can be shown.");
    expect(screen.getByText(/Could not switch the code shown/)).toBeTruthy();
    expect((screen.getByRole("button", { name: "Working tree" }) as HTMLButtonElement).disabled).toBe(true);
  });

  it("works with a server that has no review modes", async () => {
    const { mode: _, modeReason: __, workingTreeVersion: ___, ...older } = review();
    api.getReview.mockResolvedValue({ ...older, files: older.files.map(({ uncommitted: ____, ...f }) => f) });

    render(<ReviewPage reviewId="abc" />);

    await screen.findByText("src/b.cs: head of src/b.cs v1");
    expect(screen.queryByRole("group", { name: "Code shown" })).toBeNull();
    expect(document.querySelector(".uncommitted-dot")).toBeNull();
  });
});

describe("finishing", () => {
  it("closes the tab, and says the tab can be closed once the agent closes the review", async () => {
    const close = vi.spyOn(window, "close").mockImplementation(() => {});
    api.finish.mockResolvedValue({ finishedAt: "2026-10-16T12:00:00Z", head: "47be001", sentComments: 0 });
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");

    fireEvent.click(screen.getByRole("button", { name: "Finish review" }));
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Finish" })));
    expect(close).toHaveBeenCalledOnce();

    api.getReview.mockResolvedValue(review({ closed: true, finished: { at: "2026-10-16T12:00:00Z", head: "47be001" } }));
    await act(async () => events().emit("review-closed", { reviewId: "abc" }));

    await screen.findByText("Review finished and closed.");
    close.mockRestore();
  });
});

describe("the file list", () => {
  it("hides and shows again, and stays hidden after a reload", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");

    fireEvent.click(screen.getByRole("button", { name: "Hide file list" }));
    expect(screen.queryByRole("tree")).toBeNull();
    expect(screen.queryByRole("separator")).toBeNull();

    cleanup();
    render(<ReviewPage reviewId="abc" />);
    await screen.findByText("src/b.cs: head of src/b.cs v1");
    expect(screen.queryByRole("tree")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Show file list" }));
    expect(screen.getByRole("tree")).toBeTruthy();
    expect(screen.getByRole("separator", { name: "Resize the file list" })).toBeTruthy();
  });
});
