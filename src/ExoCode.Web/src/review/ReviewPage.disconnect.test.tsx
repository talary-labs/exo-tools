// @vitest-environment jsdom
import { act, cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Review } from "../api/types";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getExplanations: vi.fn(),
  getContent: vi.fn(),
}));

const filePaneRenders = vi.hoisted(() => ({ count: 0 }));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./FilePane", () => ({
  FilePane: ({ path }: { path: string }) => {
    filePaneRenders.count++;
    return <div data-testid="file-pane">{path}</div>;
  },
}));

/** An event stream that fails at once while the server is down and opens once it is up. */
class FakeEventSource {
  static all: FakeEventSource[] = [];
  static serverUp = true;
  closed = false;
  private listeners = new Map<string, ((event: Event) => void)[]>();
  constructor(readonly url: string) {
    FakeEventSource.all.push(this);
    queueMicrotask(() => {
      if (!this.closed) this.emit(FakeEventSource.serverUp ? "open" : "error");
    });
  }
  addEventListener(type: string, listener: (event: Event) => void) {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }
  close() {
    this.closed = true;
  }
  emit(type: string) {
    for (const listener of this.listeners.get(type) ?? []) listener(new Event(type));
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

const offline = () => Promise.reject(new TypeError("Failed to fetch"));
const requests = () => api.getReview.mock.calls.length + api.getThreads.mock.calls.length + api.getExplanations.mock.calls.length;

beforeEach(() => {
  FakeEventSource.all = [];
  FakeEventSource.serverUp = true;
  filePaneRenders.count = 0;
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getExplanations.mockResolvedValue({ explanations: [] });
  window.history.replaceState(null, "", "/reviews/abc?file=src%2Fa.cs");
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

async function stopServer() {
  render(<ReviewPage reviewId="abc" />);
  await screen.findByTestId("file-pane");
  vi.useFakeTimers();
  await act(() => vi.advanceTimersByTimeAsync(0));
  FakeEventSource.serverUp = false;
  for (const fn of [api.getReview, api.getThreads, api.getExplanations]) fn.mockImplementation(offline);
  await act(async () => FakeEventSource.all.at(-1)!.emit("error"));
}

describe("a review page left open after ExoCode stops", () => {
  it("keeps one banner, one timer and one stream, sends no API requests and does not re-render over an hour", async () => {
    await stopServer();
    await act(() => vi.advanceTimersByTimeAsync(60_000));
    const requestsAfterAMinute = requests();
    const rendersAfterAMinute = filePaneRenders.count;
    const streamsAfterAMinute = FakeEventSource.all.length;

    let mostTimers = 0;
    for (let minute = 0; minute < 60; minute++) {
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      mostTimers = Math.max(mostTimers, vi.getTimerCount());
    }

    expect(screen.getAllByText(/ExoCode is not running/)).toHaveLength(1);
    expect(document.querySelectorAll(".banner").length).toBe(1);
    expect(requests()).toBe(requestsAfterAMinute);
    expect(filePaneRenders.count).toBe(rendersAfterAMinute);
    expect(mostTimers).toBe(1);
    expect(FakeEventSource.all.filter((source) => !source.closed).length).toBeLessThanOrEqual(1);
    // One reconnect attempt per 30 seconds once the backoff is at its cap.
    expect(FakeEventSource.all.length - streamsAfterAMinute).toBe(120);
  });

  it("shows only the not running banner when the comments failed to load while ExoCode was shutting down", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("file-pane");
    vi.useFakeTimers();
    await act(() => vi.advanceTimersByTimeAsync(0));
    api.getThreads.mockImplementation(offline);
    await act(async () => FakeEventSource.all.at(-1)!.emit("error"));
    await act(() => vi.advanceTimersByTimeAsync(1000));
    expect(screen.getByText(/Could not load the comments/)).toBeTruthy();

    FakeEventSource.serverUp = false;
    api.getReview.mockImplementation(offline);
    await act(async () => FakeEventSource.all.at(-1)!.emit("error"));
    await act(() => vi.advanceTimersByTimeAsync(600_000));
    expect(document.querySelectorAll(".banner").length).toBe(1);
    expect(screen.getByText(/ExoCode is not running/)).toBeTruthy();

    api.getReview.mockResolvedValue(review());
    api.getThreads.mockResolvedValue({ threads: [] });
    FakeEventSource.serverUp = true;
    await act(() => vi.advanceTimersByTimeAsync(30_000));
    expect(document.querySelectorAll(".banner").length).toBe(0);
  });

  it("reloads the review, threads and explanations once and drops the banners when ExoCode is back on the same port", async () => {
    await stopServer();
    await act(() => vi.advanceTimersByTimeAsync(600_000));
    api.getReview.mockResolvedValue(review({ head: "9c1e2f0" }));
    api.getThreads.mockResolvedValue({ threads: [] });
    api.getExplanations.mockResolvedValue({ explanations: [] });
    for (const fn of [api.getReview, api.getThreads, api.getExplanations]) fn.mockClear();

    FakeEventSource.serverUp = true;
    await act(() => vi.advanceTimersByTimeAsync(30_000));

    expect(screen.queryByText(/ExoCode is not running/)).toBeNull();
    expect(document.querySelectorAll(".banner").length).toBe(0);
    expect(api.getReview).toHaveBeenCalledTimes(1);
    expect(api.getThreads).toHaveBeenCalledTimes(1);
    expect(api.getExplanations).toHaveBeenCalledTimes(1);
    expect(FakeEventSource.all.filter((source) => !source.closed).length).toBe(1);
    expect(vi.getTimerCount()).toBe(0);
  });
});
