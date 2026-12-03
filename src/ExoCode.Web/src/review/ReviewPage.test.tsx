// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { describeControls, untitledControls } from "@exo/ui";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Review, Thread } from "../api/types";
import { testAdoThread, testThread } from "../comments/testThreads";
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
  getExplanations: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./FilePane", () => ({
  FilePane: ({ path, threads }: { path: string; threads: Thread[] }) => (
    <div data-testid="file-pane">
      {path}: {threads.length} threads
    </div>
  ),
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
  files: [
    {
      path: "src/a.cs",
      oldPath: null,
      status: "modified",
      binary: false,
      large: false,
      baseBlob: "b",
      headBlob: "h",
      viewed: false,
      openThreads: 0,
      hasDrafts: false,
    },
  ],
  ...overrides,
});

beforeEach(() => {
  vi.stubGlobal("EventSource", FakeEventSource);
  Element.prototype.scrollIntoView = () => {};
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getExplanations.mockResolvedValue({ explanations: [] });
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const events = () => FakeEventSource.last!;

async function renderPage() {
  render(<ReviewPage reviewId="abc" />);
  await screen.findByTestId("file-pane");
}

describe("live updates", () => {
  it("refetches the threads when they change", async () => {
    await renderPage();
    expect(screen.getByRole("button", { name: "Send to agent (0)" })).toBeTruthy();
    api.getThreads.mockResolvedValue({ threads: [testThread("src/a.cs", "head", 3, 3, { states: ["draft"] })] });

    await act(async () => events().emit("threads-updated", { reviewId: "abc", reason: "agent-reply" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Send to agent (1)" })).toBeTruthy());
    expect(screen.getByTestId("file-pane").textContent).toContain("1 threads");
  });

  it("shows the counts in the tree", async () => {
    api.getThreads.mockResolvedValue({
      threads: [
        testThread("src/a.cs", "head", 3),
        testThread("src/a.cs", "head", 5, 5, { resolved: true }),
        testThread("src/a.cs", "head", 7, 7, { states: ["draft"] }),
      ],
    });

    await renderPage();

    await waitFor(() => expect(screen.getByText("2 open threads of yours")).toBeTruthy());
    expect(screen.getByText("Has draft comments")).toBeTruthy();
  });

  it("shows only files with active comments of any kind when the developer ticks the box", async () => {
    const file = review().files[0]!;
    api.getReview.mockResolvedValue(
      review({ files: ["src/a.cs", "src/b.cs", "src/c.cs", "src/d.cs", "src/e.cs"].map((path) => ({ ...file, path })) }),
    );
    api.getThreads.mockResolvedValue({
      threads: [
        testThread("src/a.cs", "head", 3),
        testAdoThread("src/b.cs", { line: 2 }),
        testThread("src/d.cs", "head", 3, 3, { resolved: true }),
        testAdoThread("src/e.cs", { line: 2, status: "fixed" }),
      ],
    });
    api.getExplanations.mockResolvedValue({
      explanations: [
        {
          id: "x_1",
          title: "Look",
          summary: "Here.",
          createdAt: "2026-10-15T10:00:00Z",
          steps: [{ index: 0, file: "src/c.cs", side: "head", startLine: 1, endLine: 1, note: "Look here", code: "x", changed: false, threadId: null }],
        },
      ],
    });
    await renderPage();
    await act(async () => events().emit("explanations-updated", { reviewId: "abc", count: 1 }));
    await screen.findByRole("button", { name: /Conversation/ });

    fireEvent.click(screen.getByRole("checkbox", { name: "Comments" }));

    await waitFor(() => expect(screen.queryByText("d.cs")).toBeNull());
    expect(screen.queryByText("e.cs")).toBeNull();
    expect(screen.getByText("a.cs")).toBeTruthy();
    expect(screen.getByText("b.cs")).toBeTruthy();
    expect(screen.getByText("c.cs")).toBeTruthy();
  });

  it("opens the keyboard shortcuts from the keyboard button", async () => {
    await renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Keyboard shortcuts" }));

    expect(screen.getByRole("dialog", { name: "Keyboard shortcuts" })).toBeTruthy();
  });

  it("opens the quick start guide from the header, and closes it on Escape", async () => {
    await renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Quick start" }));
    const dialog = screen.getByRole("dialog", { name: "Quick start" });
    expect(dialog.textContent).toContain("Send to agent");
    expect(dialog.textContent).toContain("Waiting for you");
    expect(document.activeElement?.textContent).toBe("Close");
    const pictures = [...dialog.querySelectorAll("dt button")];
    expect(pictures.map((b) => b.textContent)).toEqual(["Working tree", "Committed", "Whole Repo", "Conversation", "Pull Request"]);
    expect(pictures.every((b) => b.getAttribute("tabindex") === "-1")).toBe(true);

    fireEvent.keyDown(dialog, { key: "Escape" });

    expect(screen.queryByRole("dialog", { name: "Quick start" })).toBeNull();
  });

  it("closes only the status panel on Escape, leaving the page's Escape action alone", async () => {
    await renderPage();
    fireEvent.click(screen.getByRole("button", { name: "Keyboard shortcuts" }));
    const status = screen.getByRole("button", { name: /Agent is not waiting/ });
    fireEvent.click(status);

    fireEvent.keyDown(document, { key: "Escape" });

    expect(screen.queryByRole("dialog", { name: "Agent status" })).toBeNull();
    expect(screen.getByRole("dialog", { name: "Keyboard shortcuts" })).toBeTruthy();
    expect(document.activeElement).toBe(status);
  });

  it("says a batch sent before the page loaded is not taken yet", async () => {
    api.getReview.mockResolvedValue(review({ waitingBatchId: "b_0001" }));

    await renderPage();

    expect(screen.getByRole("status", { name: "Sent, not taken yet" })).toBeTruthy();
  });

  it("shows the agent's waiting state", async () => {
    await renderPage();

    await act(async () => events().emit("agent-status", { reviewId: "abc", waiting: true, lastDeliveredBatchId: null }));

    expect(screen.getByRole("status", { name: "Agent is waiting" })).toBeTruthy();
  });

  it("turns read-only when the agent closes the review", async () => {
    await renderPage();
    api.getReview.mockResolvedValue(review({ closed: true }));

    await act(async () => events().emit("review-closed", { reviewId: "abc" }));

    expect(screen.getByText("Review closed.")).toBeTruthy();
    expect((screen.getByRole("button", { name: "Finish review" }) as HTMLButtonElement).disabled).toBe(true);
    expect(screen.getByTestId("file-pane")).toBeTruthy();
  });

  it("says the review moved when another session takes it over", async () => {
    await renderPage();
    api.getReview.mockResolvedValue(review({ closed: true, takenOver: true }));

    await act(async () => events().emit("review-closed", { reviewId: "abc", takenOver: true }));

    await screen.findByText("Review moved.");
    expect(screen.queryByText("Review closed.")).toBeNull();
    expect(screen.getByRole("status", { name: "Review closed" })).toBeTruthy();
    expect((screen.getByRole("button", { name: "Finish review" }) as HTMLButtonElement).disabled).toBe(true);
  });

  it("opens read-only when the review was already taken over", async () => {
    api.getReview.mockResolvedValue(review({ closed: true, takenOver: true }));

    await renderPage();

    expect(screen.getByText("Review moved.")).toBeTruthy();
    expect((screen.getByRole("button", { name: "Finish review" }) as HTMLButtonElement).disabled).toBe(true);
  });

  it("shows a banner when the tool stops and reloads when it is back", async () => {
    await renderPage();
    api.getReview.mockRejectedValue(new Error("offline"));

    await act(async () => events().emit("error"));
    await screen.findByText(/ExoCode is not running/);

    api.getReview.mockResolvedValue(review({ head: "9c1e2f0" }));
    api.getThreads.mockClear();
    const lost = events();
    await waitFor(() => expect(events()).not.toBe(lost), { timeout: 2000 });
    await act(async () => events().emit("open"));

    await waitFor(() => expect(screen.queryByText(/ExoCode is not running/)).toBeNull());
    expect(api.getThreads).toHaveBeenCalled();
  });

  it("does not show the banner when the server still answers", async () => {
    await renderPage();

    await act(async () => events().emit("error"));

    expect(screen.queryByText(/ExoCode is not running/)).toBeNull();
  });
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
const adoOk = { state: "ok" as const, message: null, fetchedAt: "2026-10-15T10:00:00Z", loading: false };

describe("Azure DevOps", () => {
  it("lists the pull request threads in the Pull Request tab and opens their file", async () => {
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: adoOk }));
    api.getThreads.mockResolvedValue({
      threads: [testAdoThread(null), testAdoThread(null), testAdoThread("src/a.cs", { line: 4, outdated: true }), testAdoThread("src/a.cs", { line: 2 })],
    });
    await renderPage();

    const tab = await screen.findByRole("button", { name: /Pull Request/ });
    await waitFor(() => expect(tab.textContent).toBe("Pull Request3"));
    fireEvent.click(tab);

    expect(tab.getAttribute("aria-current")).toBe("page");
    expect(screen.getByTestId("file-pane").closest<HTMLElement>(".workspace")!.hidden).toBe(true);
    expect(screen.getByRole("heading", { name: "PR Comments" })).toBeTruthy();
    expect(screen.getAllByText("Pull request")).toHaveLength(2);
    fireEvent.click(screen.getByRole("button", { name: "src/a.cs" }));
    expect(screen.getByTestId("file-pane").textContent).toContain("src/a.cs");
    expect(screen.getByTestId("file-pane").closest<HTMLElement>(".workspace")!.hidden).toBe(false);
    expect(screen.getByRole("button", { name: /Changed Files/ }).getAttribute("aria-current")).toBe("page");
  });

  it("counts Azure DevOps threads in the tree", async () => {
    api.getThreads.mockResolvedValue({
      threads: [testAdoThread("src/a.cs", { line: 2 }), testAdoThread("src/a.cs", { line: 3, status: "fixed" }), testThread("src/a.cs", "head", 5)],
    });

    await renderPage();

    await waitFor(() => expect(screen.getByText("1 open pull request comment")).toBeTruthy());
    expect(screen.getByText("1 open thread of yours")).toBeTruthy();
  });

  it("puts the Pull Request tab last and explains each count on hover", async () => {
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: adoOk }));
    api.getThreads.mockResolvedValue({ threads: [testAdoThread(null)] });
    await renderPage();

    const tabs = within(screen.getByRole("navigation", { name: "Review sections" })).getAllByRole("button");
    await waitFor(() => expect(tabs.map((t) => t.textContent)).toEqual(["Changed Files1", "Whole Repo", "Commits", "Pull Request1"]));
    expect(screen.getAllByTitle("1 file changed on this branch")).toHaveLength(1);
    expect(screen.getByTitle("1 pull request comment thread shown on this tab, not in a file")).toBeTruthy();
  });

  it("hides the Pull Request tab when there is no pull request and nothing to list", async () => {
    await renderPage();

    expect(screen.queryByRole("button", { name: /Pull Request/ })).toBeNull();
    expect(screen.getByRole("button", { name: /Changed Files/ })).toBeTruthy();
  });

  it("refreshes old pull request comments when the developer comes back to the tab", async () => {
    const old = { ...adoOk, fetchedAt: new Date(Date.now() - 6 * 60_000).toISOString() };
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: old }));
    api.refreshAzureDevOps.mockResolvedValue(undefined);
    await renderPage();

    await act(async () => window.dispatchEvent(new Event("focus")));

    expect(api.refreshAzureDevOps).toHaveBeenCalledExactlyOnceWith("abc");
  });

  it("refreshes once when coming back to the tab fires both visibilitychange and focus", async () => {
    const old = { ...adoOk, fetchedAt: new Date(Date.now() - 6 * 60_000).toISOString() };
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: old }));
    api.refreshAzureDevOps.mockResolvedValue(undefined);
    await renderPage();

    await act(async () => {
      document.dispatchEvent(new Event("visibilitychange"));
      window.dispatchEvent(new Event("focus"));
    });

    expect(api.refreshAzureDevOps).toHaveBeenCalledExactlyOnceWith("abc");
  });

  it("leaves fresh pull request comments alone when the developer comes back to the tab", async () => {
    const fresh = { ...adoOk, fetchedAt: new Date().toISOString() };
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: fresh }));
    await renderPage();

    await act(async () => window.dispatchEvent(new Event("focus")));

    expect(api.refreshAzureDevOps).not.toHaveBeenCalled();
  });

  it("refreshes the pull request comments and follows the fetch over live updates", async () => {
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: adoOk }));
    api.refreshAzureDevOps.mockResolvedValue({ loading: true });
    await renderPage();
    fireEvent.click(await screen.findByRole("button", { name: /Pull Request/ }));

    await act(async () => fireEvent.click(screen.getByRole("button", { name: /Refresh PR comments/ })));
    expect(api.refreshAzureDevOps).toHaveBeenCalledWith("abc");
    expect(screen.getByRole("button", { name: /Refreshing PR comments/ })).toBeTruthy();

    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: { ...adoOk, state: "not-logged-in" } }));
    api.getThreads.mockClear();
    api.getContent.mockClear();
    await act(async () => events().emit("azure-devops-updated", { reviewId: "abc", state: "not-logged-in", loading: false }));
    await act(async () => events().emit("threads-updated", { reviewId: "abc", reason: "azure-devops" }));

    await waitFor(() => expect(screen.getByText("Run az login to see pull request comments.")).toBeTruthy());
    expect(screen.getByRole("button", { name: /Refresh PR comments/ })).toBeTruthy();
    expect(api.getThreads).toHaveBeenCalled();

    api.refreshAzureDevOps.mockClear();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(api.refreshAzureDevOps).toHaveBeenCalledWith("abc");
  });
});

describe("tooltips", () => {
  const explanation = {
    id: "x_1",
    title: "Look",
    summary: "Here.",
    createdAt: "2026-10-15T10:00:00Z",
    steps: [
      { index: 0, file: "src/a.cs", side: "head" as const, startLine: 1, endLine: 1, note: "Look here", code: "x", changed: false, threadId: null },
    ],
  };

  beforeEach(() => {
    api.getReview.mockResolvedValue(review({ pullRequest, azureDevOps: adoOk }));
    api.getTree.mockResolvedValue({ paths: ["src/a.cs", "README.md"] });
    api.getThreads.mockResolvedValue({
      threads: [
        testThread("src/a.cs", "head", 3, 3, { states: ["draft"] }),
        testThread("src/a.cs", "head", 5),
        testThread("src/a.cs", "head", 7, 7, { resolved: true }),
        testAdoThread(null),
        testAdoThread("src/a.cs", { line: 2 }),
      ],
    });
    api.getExplanations.mockResolvedValue({ explanations: [explanation] });
  });

  async function open(tab: RegExp) {
    await renderPage();
    await act(async () => events().emit("explanations-updated", { reviewId: "abc", count: 1 }));
    fireEvent.click(await screen.findByRole("button", { name: tab }));
  }

  it.each([
    ["Changed Files", () => open(/Changed Files/)],
    ["Whole Repo", async () => {
      await open(/Whole Repo/);
      await screen.findByText("README.md");
    }],
    ["Conversation", async () => {
      await open(/Conversation/);
      await screen.findByRole("list", { name: "Explanations" });
    }],
    ["Pull Request", async () => {
      await open(/Pull Request/);
      await screen.findByRole("heading", { name: "PR Comments" });
    }],
    ["Keyboard shortcuts", async () => {
      await open(/Changed Files/);
      fireEvent.click(screen.getByRole("button", { name: "Keyboard shortcuts" }));
    }],
    ["Quick start", async () => {
      await open(/Changed Files/);
      fireEvent.click(screen.getByRole("button", { name: "Quick start" }));
    }],
  ])("gives every control a tooltip in %s", async (_view, show) => {
    await show();

    expect(describeControls(untitledControls(document.body))).toEqual([]);
  });
});
