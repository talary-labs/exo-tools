// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Review, ReviewFile, Thread } from "../api/types";
import { useComments } from "../comments/CommentsContext";
import { testThread } from "../comments/testThreads";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  setViewed: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  reopen: vi.fn(),
  refreshAzureDevOps: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));

/** Stands in for the file view: the open path, its threads, a few selectable split rows and the pending comment. */
vi.mock("./FilePane", () => ({
  FilePane: ({ path, threads }: { path: string; threads: Thread[] }) => {
    const { pending } = useComments();
    return (
      <div className="file-body" data-testid="file-pane">
        <span data-testid="open-path">{path}</span>
        <table>
          <tbody>
            {[40, 41, 42].map((n) => (
              <tr key={n} data-line={n}>
                <td className="diff-line-new-num" data-side="new">
                  <span data-line-num={n}>{n}</span>
                </td>
                <td className="diff-line-new-content" data-side="new">
                  <span id={`code-${n}`}>line {n}</span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {threads
          .filter((t) => t.file === path)
          .map((t) => (
            <div key={t.id} className="thread" data-thread-id={t.id}>
              {t.id}
            </div>
          ))}
        {pending && <span data-testid="pending">{`${pending.path} ${pending.side} ${pending.startLine}-${pending.endLine}`}</span>}
      </div>
    );
  },
}));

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
  ...overrides,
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
  files: [file("src/a.cs"), file("src/b.cs"), file("src/c.cs")],
  ...overrides,
});

const pullRequest = {
  id: 111709,
  title: "Cleanup",
  url: "https://dev.azure.com/org/project/pullrequest/111709",
  isDraft: false,
  iteration: 3,
  sourceCommit: "47be001",
  matchesHead: true,
};

const scrolled: string[] = [];

beforeEach(() => {
  scrolled.length = 0;
  vi.stubGlobal("EventSource", FakeEventSource);
  Element.prototype.scrollIntoView = function (this: Element) {
    scrolled.push((this as HTMLElement).dataset.threadId ?? "");
  };
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockResolvedValue({ path: "x", side: "head", binary: false, large: false, size: 1, content: "x" });
  api.setViewed.mockResolvedValue(undefined);
  window.history.replaceState(null, "", "/reviews/abc");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

async function renderPage() {
  render(<ReviewPage reviewId="abc" />);
  await screen.findByTestId("file-pane");
}

const openPath = () => screen.getByTestId("open-path").textContent;
const press = (key: string, options: KeyboardEventInit = {}, target: Element | Window = window) =>
  act(() => {
    fireEvent.keyDown(target, { key, ...options });
  });

describe("moving between files", () => {
  it("opens the next and previous file, staying put at either end", async () => {
    await renderPage();
    expect(openPath()).toBe("src/a.cs");

    press("k");
    expect(openPath()).toBe("src/a.cs");
    press("j");
    expect(openPath()).toBe("src/b.cs");
    press("j");
    press("j");
    expect(openPath()).toBe("src/c.cs");
    press("k");
    expect(openPath()).toBe("src/b.cs");
  });

  it("moves on from the selected file when another tab is open", async () => {
    api.getReview.mockResolvedValue(review({ pullRequest }));
    await renderPage();
    press("j");
    expect(openPath()).toBe("src/b.cs");
    fireEvent.click(screen.getByRole("button", { name: /Pull Request/ }));
    expect(screen.getByTestId("file-pane").closest<HTMLElement>(".workspace")!.hidden).toBe(true);

    press("j");

    expect(screen.getByTestId("file-pane").closest<HTMLElement>(".workspace")!.hidden).toBe(false);
    expect(openPath()).toBe("src/c.cs");
  });

  it("skips files the filter hides", async () => {
    api.getReview.mockResolvedValue(review({ files: [file("src/a.cs"), file("src/b.md"), file("src/c.cs")] }));
    await renderPage();
    fireEvent.change(screen.getByLabelText("Filter files"), { target: { value: ".cs" } });
    expect(screen.queryByTitle("src/b.md")).toBeNull();
    expect(openPath()).toBe("src/a.cs");

    press("j");

    expect(openPath()).toBe("src/c.cs");
  });

  it("ignores j typed in a text box or with Ctrl held", async () => {
    await renderPage();
    const filter = screen.getByLabelText("Filter files");

    press("j", {}, filter);
    press("j", { ctrlKey: true });

    expect(openPath()).toBe("src/a.cs");
  });
});

describe("ticking as viewed", () => {
  it("ticks and unticks the open changed file", async () => {
    await renderPage();

    press("v");
    await waitFor(() => expect(api.setViewed).toHaveBeenLastCalledWith("abc", "src/a.cs", true));
    expect((screen.getByLabelText("Viewed src/a.cs") as HTMLInputElement).checked).toBe(true);

    press("v");
    await waitFor(() => expect(api.setViewed).toHaveBeenLastCalledWith("abc", "src/a.cs", false));
  });

  it("does nothing on an unchanged file", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=README.md");
    api.getTree.mockResolvedValue({ paths: ["README.md", "src/a.cs"] });
    await renderPage();
    expect(openPath()).toBe("README.md");

    press("v");

    expect(api.setViewed).not.toHaveBeenCalled();
  });
});

describe("moving between threads", () => {
  it("goes through unresolved threads across files and skips resolved ones", async () => {
    api.getThreads.mockResolvedValue({
      threads: [
        testThread("src/a.cs", "head", 10, 10, { id: "a10" }),
        testThread("src/a.cs", "head", 20, 20, { id: "a20", resolved: true }),
        testThread("src/c.cs", "head", 5, 5, { id: "c5" }),
      ],
    });
    await renderPage();
    await screen.findByText("a10");

    press("n");
    await waitFor(() => expect(scrolled).toEqual(["a10"]));

    press("n");
    await waitFor(() => expect(openPath()).toBe("src/c.cs"));
    await waitFor(() => expect(scrolled).toEqual(["a10", "c5"]));

    press("n");
    press("p");
    await waitFor(() => expect(openPath()).toBe("src/a.cs"));
    await waitFor(() => expect(scrolled).toEqual(["a10", "c5", "a10"]));
  });
});

describe("commenting from the keyboard", () => {
  it("opens the editor on the lines of the text selection", async () => {
    await renderPage();
    window.getSelection()!.setBaseAndExtent(document.getElementById("code-40")!.firstChild!, 0, document.getElementById("code-42")!.firstChild!, 3);

    press("c");

    expect(screen.getByTestId("pending").textContent).toBe("src/a.cs head 40-42");
  });

  it("says to select lines first when nothing is selected", async () => {
    await renderPage();
    window.getSelection()!.removeAllRanges();

    press("c");

    expect(screen.queryByTestId("pending")).toBeNull();
    expect(screen.getByText("Select lines first").getAttribute("role")).toBe("status");
  });
});

describe("the help overlay", () => {
  it("opens on ? and closes on Esc or ?", async () => {
    await renderPage();

    press("?", { shiftKey: true });
    const dialog = screen.getByRole("dialog", { name: "Keyboard shortcuts" });
    expect(dialog.textContent).toContain("Next / previous file");
    expect(dialog.textContent).toContain("Ctrl+Enter");

    fireEvent.keyDown(document.activeElement!, { key: "Escape" });
    expect(screen.queryByRole("dialog")).toBeNull();

    press("?");
    fireEvent.keyDown(document.activeElement!, { key: "?" });
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("keeps the focus inside and blocks other shortcuts while open", async () => {
    await renderPage();
    press("?");
    const close = screen.getByRole("button", { name: "Close" });
    expect(document.activeElement).toBe(close);

    fireEvent.keyDown(close, { key: "Tab" });
    expect(document.activeElement).toBe(close);
    fireEvent.keyDown(close, { key: "j" });

    expect(openPath()).toBe("src/a.cs");
  });

  it("shows Cmd+Enter on macOS", async () => {
    vi.stubGlobal("navigator", { ...navigator, platform: "MacIntel" });
    await renderPage();

    press("?");

    expect(screen.getByRole("dialog").textContent).toContain("Cmd+Enter");
  });
});

describe("finishing", () => {
  it("keeps saying finished when the agent takes the finish and the tool then stops", async () => {
    await renderPage();
    await act(async () => FakeEventSource.last!.emit("agent-status", { reviewId: "abc", waiting: true, lastDeliveredBatchId: "b_0001" }));
    api.finish.mockResolvedValue({ finishedAt: "2026-10-15T10:40:00Z", head: "47be001c0ffee", sentComments: 0 });
    api.getReview.mockRejectedValue(new Error("offline"));

    fireEvent.click(screen.getByRole("button", { name: "Finish review" }));
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Finish" })));
    await act(async () => FakeEventSource.last!.emit("agent-status", { reviewId: "abc", waiting: false, lastDeliveredBatchId: "b_0002" }));
    await act(async () => FakeEventSource.last!.emit("error"));

    await screen.findByText(/ExoCode is not running/);
    expect(screen.getByRole("status", { name: "Finished at 47be001" })).toBeTruthy();
    expect(screen.queryByText("Agent is working")).toBeNull();
  });

  it("keeps the finish when a review load that started earlier answers late", async () => {
    await renderPage();
    let answerLate: (value: Review) => void = () => {};
    api.getReview.mockReturnValueOnce(new Promise<Review>((resolve) => (answerLate = resolve)));
    await act(async () => FakeEventSource.last!.emit("review-updated", { reviewId: "abc" }));
    api.finish.mockResolvedValue({ finishedAt: "2026-10-15T10:40:00Z", head: "47be001c0ffee", sentComments: 0 });
    api.getReview.mockResolvedValue(review({ finished: { at: "2026-10-15T10:40:00Z", head: "47be001c0ffee" } }));

    fireEvent.click(screen.getByRole("button", { name: "Finish review" }));
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Finish" })));
    await act(async () => answerLate(review()));

    expect(screen.getByRole("status", { name: "Finished at 47be001" })).toBeTruthy();
  });

  it("reopens a finished review and offers to finish it again", async () => {
    api.getReview.mockResolvedValue(review({ finished: { at: "2026-10-15T10:40:00Z", head: "47be001c0ffee" } }));
    await renderPage();
    api.reopen.mockResolvedValue(undefined);
    api.getReview.mockResolvedValue(review());

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Reopen review" })));

    expect(api.reopen).toHaveBeenCalledWith("abc");
    expect(screen.getByRole("button", { name: "Finish review" })).toBeTruthy();
    expect(screen.queryByRole("status", { name: "Finished at 47be001" })).toBeNull();
  });
});
