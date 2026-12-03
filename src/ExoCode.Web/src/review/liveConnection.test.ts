import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { connectLive, maxRetryMs, retryDelay } from "./liveConnection";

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
  static get open() {
    return FakeEventSource.all.filter((source) => !source.closed);
  }
}

const last = () => FakeEventSource.all.at(-1)!;

let serverAnswers: ReturnType<typeof vi.fn<() => Promise<boolean>>>;
let onDown: ReturnType<typeof vi.fn<() => void>>;
let onBack: ReturnType<typeof vi.fn<() => void>>;

const connect = () => connectLive({ url: "/api/events", listeners: {}, serverAnswers, onDown, onBack });

beforeEach(() => {
  vi.useFakeTimers();
  vi.stubGlobal("EventSource", FakeEventSource);
  FakeEventSource.all = [];
  FakeEventSource.serverUp = true;
  serverAnswers = vi.fn(() => Promise.resolve(FakeEventSource.serverUp));
  onDown = vi.fn();
  onBack = vi.fn();
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe("retryDelay", () => {
  it("doubles from one second and stops at 30 seconds", () => {
    expect([0, 1, 2, 3, 4, 5, 6, 20].map(retryDelay)).toEqual([1000, 2000, 4000, 8000, 16000, 30000, 30000, 30000]);
  });
});

describe("a server that stays away for an hour", () => {
  it("keeps at most one stream and one timer, backs off to 30 seconds, and probes and reports once", async () => {
    connect();
    await vi.advanceTimersByTimeAsync(0);
    FakeEventSource.serverUp = false;
    last().emit("error");

    let mostTimers = 0;
    let mostOpen = 0;
    for (let second = 0; second < 3600; second++) {
      await vi.advanceTimersByTimeAsync(1000);
      mostTimers = Math.max(mostTimers, vi.getTimerCount());
      mostOpen = Math.max(mostOpen, FakeEventSource.open.length);
    }

    expect(mostTimers).toBe(1);
    expect(mostOpen).toBeLessThanOrEqual(1);
    // Five attempts in the first 31 seconds, then one per 30 seconds.
    const attempts = FakeEventSource.all.length - 1;
    const steady = Math.floor((3_600_000 - 31_000) / maxRetryMs);
    expect(attempts).toBeGreaterThanOrEqual(5 + steady - 1);
    expect(attempts).toBeLessThanOrEqual(5 + steady + 1);
    expect(serverAnswers).toHaveBeenCalledTimes(1);
    expect(onDown).toHaveBeenCalledTimes(1);
    expect(onBack).not.toHaveBeenCalled();
  });

  it("reconnects within 30 seconds of the server coming back, reports it once and starts the backoff again", async () => {
    connect();
    await vi.advanceTimersByTimeAsync(0);
    FakeEventSource.serverUp = false;
    last().emit("error");
    await vi.advanceTimersByTimeAsync(3_600_000);

    FakeEventSource.serverUp = true;
    await vi.advanceTimersByTimeAsync(maxRetryMs);

    expect(onBack).toHaveBeenCalledTimes(1);
    expect(FakeEventSource.open).toEqual([last()]);
    expect(vi.getTimerCount()).toBe(0);

    FakeEventSource.serverUp = false;
    last().emit("error");
    const before = FakeEventSource.all.length;
    await vi.advanceTimersByTimeAsync(1000);
    expect(FakeEventSource.all.length).toBe(before + 1);
    expect(onDown).toHaveBeenCalledTimes(2);
  });
});

describe("a dropped stream while the server still answers", () => {
  it("reopens without reporting the server as down", async () => {
    connect();
    await vi.advanceTimersByTimeAsync(0);

    last().emit("error");
    await vi.advanceTimersByTimeAsync(1000);

    expect(onDown).not.toHaveBeenCalled();
    expect(onBack).toHaveBeenCalledTimes(1);
    expect(FakeEventSource.open.length).toBe(1);
  });
});

describe("closing", () => {
  it("closes the stream and cancels a pending reconnect", async () => {
    const close = connect();
    await vi.advanceTimersByTimeAsync(0);
    FakeEventSource.serverUp = false;
    last().emit("error");

    close();
    await vi.advanceTimersByTimeAsync(60_000);

    expect(FakeEventSource.all.length).toBe(1);
    expect(FakeEventSource.open).toEqual([]);
    expect(vi.getTimerCount()).toBe(0);
    expect(onDown).not.toHaveBeenCalled();
  });
});
