import { describe, expect, it, vi } from "vitest";
import { ContentCache, contentRequests, prefetchFile } from "./contentCache";
import type { FileContent, ReviewFile, Side } from "./types";

const content = (path: string, side: Side, text = "x"): FileContent => ({ path, side, binary: false, large: false, size: text.length, content: text });

function cache(capacity = 20) {
  const fetch = vi.fn((_: string, path: string, side: Side) => Promise.resolve(content(path, side)));
  return { fetch, cache: new ContentCache(fetch, capacity) };
}

describe("the content cache", () => {
  it("answers a second request for the same blob without fetching", async () => {
    const { fetch, cache: c } = cache();

    await c.get("r", "a.cs", "head", "h1");
    await c.get("r", "a.cs", "head", "h1");

    expect(fetch).toHaveBeenCalledTimes(1);
    expect(c.peek("r", "a.cs", "head", "h1")?.path).toBe("a.cs");
  });

  it("misses when the blob id changes", async () => {
    const { fetch, cache: c } = cache();

    await c.get("r", "a.cs", "head", "h1");
    await c.get("r", "a.cs", "head", "h2");

    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it("shares a request that is still in flight", async () => {
    const { fetch, cache: c } = cache();

    await Promise.all([c.get("r", "a.cs", "head", "h1"), c.get("r", "a.cs", "head", "h1")]);

    expect(fetch).toHaveBeenCalledTimes(1);
  });

  it("drops the least recently used entry past its capacity", async () => {
    const { cache: c } = cache(2);

    await c.get("r", "a.cs", "head", "1");
    await c.get("r", "b.cs", "head", "1");
    c.peek("r", "a.cs", "head", "1");
    await c.get("r", "c.cs", "head", "1");

    expect(c.has("r", "a.cs", "head", "1")).toBe(true);
    expect(c.has("r", "b.cs", "head", "1")).toBe(false);
    expect(c.has("r", "c.cs", "head", "1")).toBe(true);
  });

  it("never caches content without a blob id, and refetches on force", async () => {
    const { fetch, cache: c } = cache();

    await c.get("r", "README.md", "head", null);
    await c.get("r", "README.md", "head", null);
    await c.get("r", "a.cs", "head", "h1");
    await c.get("r", "a.cs", "head", "h1", true);

    expect(fetch).toHaveBeenCalledTimes(4);
  });

  it("forgets a failed request", async () => {
    const fetch = vi.fn().mockRejectedValueOnce(new Error("offline")).mockResolvedValue(content("a.cs", "head"));
    const c = new ContentCache(fetch);

    await expect(c.get("r", "a.cs", "head", "h1")).rejects.toThrow("offline");
    await c.get("r", "a.cs", "head", "h1");

    expect(fetch).toHaveBeenCalledTimes(2);
  });
});

describe("what a file loads", () => {
  it("loads the sides each kind of change shows", () => {
    expect(contentRequests("modified", "b", "h").map((r) => r.side)).toEqual(["base", "head"]);
    expect(contentRequests("added", null, "h").map((r) => r.side)).toEqual(["head"]);
    expect(contentRequests("deleted", "b", null).map((r) => r.side)).toEqual(["base"]);
    expect(contentRequests(null, null, null)).toEqual([{ side: "head", blob: null }]);
  });

  it("prefetches both sides of a changed file and skips binary files", async () => {
    const { fetch, cache: c } = cache();
    const change = { path: "a.cs", status: "modified", binary: false, baseBlob: "b", headBlob: "h" } as ReviewFile;

    prefetchFile("r", change, c);
    prefetchFile("r", { ...change, path: "logo.png", binary: true }, c);
    await Promise.resolve();

    expect(fetch.mock.calls.map((call) => [call[1], call[2]])).toEqual([
      ["a.cs", "base"],
      ["a.cs", "head"],
    ]);
  });
});
