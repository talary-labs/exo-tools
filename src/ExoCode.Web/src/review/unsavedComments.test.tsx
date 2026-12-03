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

/** Stands in for the diff: its path, a control that starts a comment on line 2, and the editors of its new comments. */
vi.mock("./DiffPane", () => ({
  DiffPane: ({ newPath }: { newPath: string }) => {
    const comments = useComments();
    return (
      <div data-testid="diff">
        {newPath}
        <button type="button" onClick={() => comments.startComment({ path: newPath, side: "head", startLine: 2, endLine: 2 })}>
          Comment on line 2
        </button>
        <LineExtras data={{ threads: [], newComments: comments.pendings.filter((p) => p.path === newPath), steps: [] }} />
      </div>
    );
  },
}));

class FakeEventSource {
  addEventListener() {}
  close() {}
}

/** Reports every observed file as near the screen, so the All changes view loads them all. */
class NearIntersectionObserver {
  constructor(private readonly callback: IntersectionObserverCallback) {}
  observe(target: Element) {
    const entry = { target, isIntersecting: true, boundingClientRect: { height: 300 } } as unknown as IntersectionObserverEntry;
    queueMicrotask(() => this.callback([entry], this as unknown as IntersectionObserver));
  }
  unobserve() {}
  disconnect() {}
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
  window.sessionStorage.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("IntersectionObserver", NearIntersectionObserver);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review([file("src/a.cs"), file("src/b.cs"), file("src/c.cs")]));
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

async function openFile(path: string) {
  fireEvent.click(within(screen.getByRole("tree")).getByTitle(path));
  await waitFor(() => expect(screen.getByTestId("diff").firstChild?.textContent).toBe(path));
}

/** Opens the review on src/a.cs and types a new comment there that is not saved. */
async function typeOnA(text = "Rename this") {
  window.history.replaceState(null, "", "/reviews/abc?file=src%2Fa.cs");
  render(<ReviewPage reviewId="abc" />);
  await screen.findByTestId("diff");
  fireEvent.click(screen.getByRole("button", { name: "Comment on line 2" }));
  fireEvent.change(screen.getByRole("textbox", { name: "New comment" }), { target: { value: text } });
}

const treeRow = (path: string) => screen.getAllByRole("treeitem").find((row) => row.querySelector(`[title="${path}"]`))!;

describe("an unsaved comment", () => {
  it("is still there after the developer browses other files and comes back", async () => {
    await typeOnA();

    await openFile("src/b.cs");
    expect(screen.queryByRole("textbox", { name: "New comment" })).toBeNull();
    await openFile("src/a.cs");

    expect((screen.getByRole("textbox", { name: "New comment" }) as HTMLTextAreaElement).value).toBe("Rename this");
  });

  it("is kept when the developer starts another comment in another file", async () => {
    await typeOnA();

    await openFile("src/b.cs");
    fireEvent.click(screen.getByRole("button", { name: "Comment on line 2" }));
    fireEvent.change(screen.getByRole("textbox", { name: "New comment" }), { target: { value: "And this" } });
    await openFile("src/a.cs");

    expect((screen.getByRole("textbox", { name: "New comment" }) as HTMLTextAreaElement).value).toBe("Rename this");
  });

  it("marks its file in the tree", async () => {
    await typeOnA();
    await openFile("src/b.cs");

    expect(within(treeRow("src/a.cs")).getByText("Has an unsaved comment")).toBeTruthy();
    expect(within(treeRow("src/b.cs")).queryByText("Has an unsaved comment")).toBeNull();
  });

  it("keeps its file in the tree when the developer shows only files with comments", async () => {
    await typeOnA();

    fireEvent.click(screen.getByRole("checkbox", { name: "Comments" }));

    await waitFor(() => expect(screen.queryByTitle("src/b.cs")).toBeNull());
    expect(treeRow("src/a.cs")).toBeTruthy();
  });

  it("is back after the page reloads in the same tab", async () => {
    await typeOnA();

    cleanup();
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");

    expect((screen.getByRole("textbox", { name: "New comment" }) as HTMLTextAreaElement).value).toBe("Rename this");
  });

  it("is forgotten once saved as a draft", async () => {
    await typeOnA();

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Save draft" })));

    expect(api.createThread).toHaveBeenCalledWith("abc", expect.objectContaining({ file: "src/a.cs", body: "Rename this" }));
    await waitFor(() => expect(screen.queryByRole("textbox", { name: "New comment" })).toBeNull());
    expect(screen.queryByText("Has an unsaved comment")).toBeNull();
    expect(window.sessionStorage.length).toBe(0);
  });

  it("is forgotten once cancelled", async () => {
    await typeOnA();

    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(screen.queryByRole("textbox", { name: "New comment" })).toBeNull();
    expect(screen.queryByText("Has an unsaved comment")).toBeNull();
    await waitFor(() => expect(window.sessionStorage.length).toBe(0));
    await openFile("src/b.cs");
    await openFile("src/a.cs");
    expect(screen.queryByRole("textbox", { name: "New comment" })).toBeNull();
  });

  it("shows in the All changes view under its file", async () => {
    await typeOnA();

    fireEvent.click(screen.getByRole("button", { name: "All changes" }));

    const section = await screen.findByRole("region", { name: "src/a.cs" });
    await waitFor(() => expect((within(section).getByRole("textbox", { name: "New comment" }) as HTMLTextAreaElement).value).toBe("Rename this"));
    expect(within(screen.getByRole("region", { name: "src/b.cs" })).queryByRole("textbox")).toBeNull();
  });
});
