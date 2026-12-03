// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "../api/client";
import { contentCache } from "../api/contentCache";
import type { Explanation, Review, ReviewFile, Side, Thread } from "../api/types";
import { testAdoThread, testComment, testThread } from "../comments/testThreads";
import { ReviewPage, unauthorizedMessage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  getExplanations: vi.fn(),
  dismissExplanation: vi.fn(),
  createThread: vi.fn(),
  setViewed: vi.fn(),
  setMode: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  refreshAzureDevOps: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./DiffPane", async () => {
  const { TestLines } = await import("./testLines");
  return { DiffPane: (props: { newPath: string; pointer: null }) => <TestLines kind="diff" path={props.newPath} pointer={props.pointer} /> };
});
vi.mock("./CodeView", async () => {
  const { TestLines } = await import("./testLines");
  return { CodeView: (props: { path: string; pointer: null }) => <TestLines kind="code" path={props.path} pointer={props.pointer} /> };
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
  files: [file("src/a.cs"), file("src/b.cs")],
});

const explanation = (overrides: Partial<Explanation> = {}): Explanation => ({
  id: "x_1",
  title: "How retries work",
  summary: "Three tries with **backoff**.",
  createdAt: "2026-10-15T10:00:00Z",
  steps: [
    { index: 0, file: "src/a.cs", side: "head", startLine: 2, endLine: 3, note: "Counts the tries.", code: "head line 2\nhead line 3", changed: false, threadId: null },
    { index: 1, file: "src/b.cs", side: "head", startLine: 5, endLine: 5, note: "Waits here.", code: "old wait", changed: true, threadId: null },
  ],
  ...overrides,
});

const twentyLines = (side: Side) => Array.from({ length: 20 }, (_, i) => `${side} line ${i + 1}`).join("\n") + "\n";

const scrolled: string[] = [];

beforeEach(() => {
  scrolled.length = 0;
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = function (this: Element) {
    scrolled.push(this.getAttribute("data-line-num") ?? "");
  };
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getTree.mockResolvedValue({ paths: ["docs/readme.md", "src/a.cs", "src/b.cs"] });
  api.getExplanations.mockResolvedValue({ explanations: [] });
  api.dismissExplanation.mockResolvedValue(undefined);
  api.createThread.mockResolvedValue({});
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: twentyLines(side) }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const events = () => FakeEventSource.last!;
const shownPointer = () => screen.getByTestId("pointer").textContent;

async function openAt(address: string) {
  window.history.replaceState(null, "", address);
  render(<ReviewPage reviewId="abc" />);
  await screen.findByTestId("pointer");
}

describe("opening a pointer link", () => {
  it("opens a changed file, highlights the lines and scrolls to the first one", async () => {
    await openAt("/reviews/abc?file=src/b.cs&lines=3-4");

    expect(shownPointer()).toBe("diff src/b.cs head:3-4");
    await waitFor(() => expect(scrolled).toContain("3"));
  });

  it("opens the lines of an old link to an agent note and shows no note", async () => {
    await openAt("/reviews/abc?file=src/b.cs&lines=3-4&note=n_1");

    expect(shownPointer()).toBe("diff src/b.cs head:3-4");
    expect(screen.queryByText(/note/i)).toBeNull();
  });

  it("switches to the whole repo for a file the branch did not change", async () => {
    await openAt("/reviews/abc?file=docs/readme.md&lines=2");

    expect(shownPointer()).toBe("code docs/readme.md head:2-2");
    expect(screen.getByRole("button", { name: /Whole Repo/ }).getAttribute("aria-current")).toBe("page");
  });

  it("shows the file and says the lines no longer exist when they are past its end", async () => {
    await openAt("/reviews/abc?file=src/b.cs&lines=900-910");

    await screen.findByText("Lines 900-910 no longer exist in this file.");
    expect(shownPointer()).toBe("diff src/b.cs none");
  });

  it("follows the address when the browser goes back to a pointer", async () => {
    await openAt("/reviews/abc?file=src/b.cs&lines=3");
    window.history.pushState(null, "", "/reviews/abc?file=src/a.cs&lines=5-6");

    await act(async () => window.dispatchEvent(new PopStateEvent("popstate")));

    await waitFor(() => expect(shownPointer()).toBe("diff src/a.cs head:5-6"));
  });

  it("shows only the open-from-the-review-link message when the API refuses the browser", async () => {
    api.getReview.mockRejectedValue(new ApiError(401, "GET failed with 401", "unauthorized"));
    window.history.replaceState(null, "", "/reviews/abc?file=src/b.cs&lines=3");

    render(<ReviewPage reviewId="abc" />);

    await screen.findByText(unauthorizedMessage);
    expect(screen.queryByText("feature/x")).toBeNull();
    expect(screen.queryByRole("tree")).toBeNull();
  });
});

describe("explanations", () => {
  it("leave the Conversation tab hidden while there are none", async () => {
    await openAt("/reviews/abc?file=src/b.cs");

    expect(screen.queryByRole("button", { name: /Conversation/ })).toBeNull();
  });

  it("show as a card with the summary and each step, and open a step's lines", async () => {
    api.getExplanations.mockResolvedValue({ explanations: [explanation()] });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation1" }));
    const card = within(screen.getByRole("list", { name: "Explanations" })).getByRole("listitem", { name: "How retries work" });
    expect(within(card).getByText("backoff").tagName).toBe("STRONG");
    const steps = within(card).getByRole("list", { name: "Steps of How retries work" });
    expect(within(steps).getAllByRole("listitem").map((step) => step.textContent)).toEqual([
      expect.stringContaining("Counts the tries."),
      expect.stringContaining("Lines changed"),
    ]);
    await act(async () => fireEvent.click(within(steps).getByRole("button", { name: "src/a.cs" })));

    expect(new URLSearchParams(window.location.search).get("lines")).toBe("2-3");
    await waitFor(() => expect(shownPointer()).toBe("diff src/a.cs head:2-3"));
  });

  it("go away when dismissed", async () => {
    api.getExplanations.mockResolvedValue({ explanations: [explanation()] });
    await openAt("/reviews/abc?file=src/b.cs");
    fireEvent.click(await screen.findByRole("button", { name: "Conversation1" }));
    api.getExplanations.mockResolvedValue({ explanations: [] });

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Dismiss" })));

    expect(api.dismissExplanation).toHaveBeenCalledWith("abc", "x_1");
    await waitFor(() => expect(screen.queryByRole("list", { name: "Explanations" })).toBeNull());
    expect(screen.getByText(/^Nothing here yet/)).toBeTruthy();
  });

  it("report a failed load", async () => {
    api.getExplanations.mockRejectedValue(new ApiError(500, "GET failed with 500"));
    await openAt("/reviews/abc?file=src/b.cs");

    expect(await screen.findByText(/Could not load the explanations/)).toBeTruthy();
  });

  it("keep the tab count current from live updates", async () => {
    await openAt("/reviews/abc?file=src/b.cs");

    api.getExplanations.mockResolvedValue({ explanations: [explanation(), explanation({ id: "x_2", createdAt: "2026-10-15T11:00:00Z" })] });
    await act(async () => events().emit("explanations-updated", { reviewId: "abc", count: 2 }));

    await screen.findByRole("button", { name: "Conversation2" });
  });
});

describe("the pointer bar", () => {
  it("offers the lines the agent points at and shows them only on Show", async () => {
    await openAt("/reviews/abc?file=src/b.cs");

    await act(async () =>
      events().emit("agent-pointed", { reviewId: "abc", kind: "lines", file: "src/a.cs", side: "head", startLine: 5, endLine: 6 }),
    );

    const bar = screen.getByRole("status", { name: "" });
    expect(bar.textContent).toContain("Agent points at src/a.cs:5-6");
    expect(shownPointer()).toBe("diff src/b.cs none");
    await act(async () => fireEvent.click(within(bar).getByRole("button", { name: "Show" })));

    await waitFor(() => expect(shownPointer()).toBe("diff src/a.cs head:5-6"));
    expect(screen.queryByText(/Agent points at/)).toBeNull();
  });

  it("opens the explanation's card on Open", async () => {
    api.getExplanations.mockResolvedValue({ explanations: [explanation()] });
    await openAt("/reviews/abc?file=src/b.cs");

    await act(async () => events().emit("agent-pointed", { reviewId: "abc", kind: "explanation", explanationId: "x_1", title: "How retries work" }));
    expect(screen.getByText(/Agent explained:/).textContent).toContain("How retries work");
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Open" })));

    expect(screen.getByRole("listitem", { name: "How retries work" }).className).toContain("focused");
  });

  it("opens the explanation's card when it arrives after Open", async () => {
    await openAt("/reviews/abc?file=src/b.cs");
    await act(async () => events().emit("agent-pointed", { reviewId: "abc", kind: "explanation", explanationId: "x_1", title: "How retries work" }));
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Open" })));

    api.getExplanations.mockResolvedValue({ explanations: [explanation()] });
    await act(async () => events().emit("explanations-updated", { reviewId: "abc", count: 1 }));

    await waitFor(() => expect(screen.getByRole("listitem", { name: "How retries work" }).className).toContain("focused"));
  });

  it("does not focus the card again on a later visit to the Conversation tab", async () => {
    api.getExplanations.mockResolvedValue({ explanations: [explanation()] });
    await openAt("/reviews/abc?file=src/b.cs");
    await act(async () => events().emit("agent-pointed", { reviewId: "abc", kind: "explanation", explanationId: "x_1", title: "How retries work" }));
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Open" })));

    fireEvent.click(screen.getByRole("button", { name: /Changed Files/ }));
    fireEvent.click(screen.getByRole("button", { name: "Conversation1" }));

    expect(screen.getByRole("listitem", { name: "How retries work" }).className).not.toContain("focused");
  });

  it("goes away on close and leaves the page where it was", async () => {
    await openAt("/reviews/abc?file=src/b.cs");
    await act(async () =>
      events().emit("agent-pointed", { reviewId: "abc", kind: "lines", file: "src/a.cs", side: "head", startLine: 1, endLine: 1 }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Close" }));

    expect(screen.queryByText(/Agent points at/)).toBeNull();
    expect(shownPointer()).toBe("diff src/b.cs none");
  });
});

describe("the Conversation tab", () => {
  const agentReply = (thread: Thread, body: string): Thread => ({
    ...thread,
    comments: [...thread.comments, testComment({ author: { kind: "agent", name: "Agent" }, body })],
  });

  it("is shown when the agent only replied in threads", async () => {
    api.getThreads.mockResolvedValue({ threads: [agentReply(testThread("src/a.cs", "head", 10, 12), "Done.")] });
    await openAt("/reviews/abc?file=src/b.cs");

    const tab = await screen.findByRole("button", { name: "Conversation1" });
    expect(within(tab).getByText("1").getAttribute("title")).toBe(
      "0 explanations, 0 drafts to send, 0 threads with the agent, 1 thread waiting for you, 0 threads done",
    );
  });

  it("lists the drafts and sends them all as one batch", async () => {
    api.getThreads.mockResolvedValue({
      threads: [
        testThread("src/a.cs", "head", 1, 1, { states: ["draft"] }),
        testThread("src/a.cs", "head", 5, 5, { states: ["draft"] }),
        testThread("src/b.cs", "head", 2, 2, { states: ["draft"] }),
      ],
    });
    api.send.mockResolvedValue({ batchId: "b_0001", commentCount: 3 });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation3" }));
    const drafts = within(screen.getByRole("list", { name: "Drafts" })).getAllByRole("listitem");
    expect(drafts.map((d) => d.textContent)).toEqual([
      expect.stringContaining("src/a.csline 1"),
      expect.stringContaining("src/a.csline 5"),
      expect.stringContaining("src/b.csline 2"),
    ]);
    await act(async () => fireEvent.click(within(screen.getByRole("main")).getByRole("button", { name: "Send to agent (3)" })));

    expect(api.send).toHaveBeenCalledOnce();
  });

  it("shows each thread in full, with Edit and Delete on drafts and Reply and Resolve once sent", async () => {
    api.getThreads.mockResolvedValue({
      threads: [testThread("src/a.cs", "head", 1, 1, { states: ["draft"] }), agentReply(testThread("src/a.cs", "head", 10, 12), "Renamed it.")],
    });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation2" }));
    const draft = within(screen.getByRole("list", { name: "Drafts" })).getByRole("listitem");
    expect(within(draft).getByRole("button", { name: "Edit" })).toBeTruthy();
    expect(within(draft).getByRole("button", { name: "Delete" })).toBeTruthy();
    expect(within(draft).queryByRole("button", { name: "Reply" })).toBeNull();
    expect(within(draft).queryByRole("button", { name: "Resolve" })).toBeNull();
    const waiting = within(screen.getByRole("list", { name: "Waiting for you" })).getByRole("listitem");
    expect(within(waiting).getByRole("button", { name: "Reply" })).toBeTruthy();
    expect(within(waiting).getByRole("button", { name: "Resolve" })).toBeTruthy();
  });

  it("lists a sent comment under With the agent until the agent answers", async () => {
    api.getThreads.mockResolvedValue({ threads: [testThread("src/a.cs", "head", 4, 4, { states: ["sent"] })] });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation1" }));

    expect(within(screen.getByRole("list", { name: "With the agent" })).getByRole("listitem").textContent).toContain("src/a.csline 4");
    expect(screen.queryByRole("list", { name: "Waiting for you" })).toBeNull();
  });

  it("shows only the sections with something in them, and opens and closes Drafts and With the agent together", async () => {
    api.getThreads.mockResolvedValue({
      threads: [testThread("src/a.cs", "head", 1, 1, { states: ["draft"] }), testThread("src/a.cs", "head", 4, 4, { states: ["sent"] })],
    });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation2" }));
    expect(screen.queryByRole("region", { name: "Explanations" })).toBeNull();
    expect(screen.queryByRole("region", { name: "Waiting for you" })).toBeNull();
    expect(screen.queryByRole("region", { name: "Done" })).toBeNull();

    const toggle = screen.getByRole("button", { name: /^Drafts/ });
    fireEvent.click(toggle);
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    expect(screen.getByRole("button", { name: /^With the agent/ }).getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByRole("list", { name: "Drafts" })).toBeNull();
    expect(screen.queryByRole("list", { name: "With the agent" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: /^With the agent/ }));
    expect(screen.getByRole("list", { name: "Drafts" })).toBeTruthy();
    expect(screen.getByRole("list", { name: "With the agent" })).toBeTruthy();
  });

  it("lists an open thread the agent answered under Waiting for you and opens its lines", async () => {
    api.getThreads.mockResolvedValue({ threads: [agentReply(testThread("src/a.cs", "head", 10, 12), "Renamed it to **retryCount**.")] });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation1" }));
    const item = within(screen.getByRole("list", { name: "Waiting for you" })).getByRole("listitem");
    expect(item.textContent).toContain("lines 10-12");
    expect(item.textContent).toContain("Agent");
    expect(within(item).getByText("retryCount").tagName).toBe("STRONG");
    await act(async () => fireEvent.click(within(item).getByRole("button", { name: "src/a.cs" })));

    expect(new URLSearchParams(window.location.search).get("lines")).toBe("10-12");
    await waitFor(() => expect(shownPointer()).toBe("diff src/a.cs head:10-12"));
  });

  it("lists a resolved thread the agent replied in under Done", async () => {
    api.getThreads.mockResolvedValue({
      threads: [agentReply(testThread("src/a.cs", "head", 3, 3, { resolved: true }), "Fixed.")],
    });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation1" }));

    const done = within(screen.getByRole("list", { name: "Done" })).getByRole("listitem");
    fireEvent.click(within(done).getByTitle("Show the thread"));
    expect(done.textContent).toContain("Fixed.");
    expect(screen.queryByRole("list", { name: "Waiting for you" })).toBeNull();
  });

  it("marks an Azure DevOps thread the agent replied in", async () => {
    api.getThreads.mockResolvedValue({ threads: [agentReply(testAdoThread("src/a.cs", { line: 2 }), "Renamed.")] });
    await openAt("/reviews/abc?file=src/b.cs");

    fireEvent.click(await screen.findByRole("button", { name: "Conversation1" }));

    const item = within(screen.getByRole("list", { name: "Waiting for you" })).getByRole("listitem");
    expect(within(item).getByRole("img", { name: "Azure DevOps" })).toBeTruthy();
  });
});

describe("clearing the pointer", () => {
  const address = "/reviews/abc?file=src%2Fb.cs&lines=3-4&side=head";

  it("keeps it on a click inside the range and clears it on a click on another line", async () => {
    await openAt(address);

    fireEvent.click(screen.getByTestId("line-3"));
    expect(shownPointer()).toBe("diff src/b.cs head:3-4");

    fireEvent.click(screen.getByTestId("line-10"));

    expect(shownPointer()).toBe("diff src/b.cs none");
    expect(window.location.search).toBe("?file=src%2Fb.cs");
  });

  it("clears it on Esc", async () => {
    await openAt(address);

    act(() => {
      fireEvent.keyDown(window, { key: "Escape" });
    });

    expect(shownPointer()).toBe("diff src/b.cs none");
    expect(window.location.search).toBe("?file=src%2Fb.cs");
  });

  it("clears it when another file opens", async () => {
    await openAt(address);

    fireEvent.click(within(screen.getByRole("tree")).getByTitle("src/a.cs"));

    await waitFor(() => expect(shownPointer()).toBe("diff src/a.cs none"));
    expect(window.location.search).toBe("?file=src%2Fa.cs");
  });
});
