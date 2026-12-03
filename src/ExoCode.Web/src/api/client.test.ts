import { afterEach, describe, expect, it, vi } from "vitest";
import { api, ApiError, isReviewClosedError, urls } from "./client";
import type { ThreadList } from "./types";

describe("urls", () => {
  it("builds the review url", () => {
    expect(urls.review("a1b2c3d4e5f6")).toBe("/api/reviews/a1b2c3d4e5f6");
  });

  it("builds the tree url", () => {
    expect(urls.tree("a1b2c3d4e5f6")).toBe("/api/reviews/a1b2c3d4e5f6/tree");
  });

  it("builds the content url with an encoded path", () => {
    expect(urls.content("abc", "src/My File & Co.cs", "base", false)).toBe(
      "/api/reviews/abc/content?path=src%2FMy+File+%26+Co.cs&side=base&force=false",
    );
  });

  it("builds the content url with force", () => {
    expect(urls.content("abc", "big.json", "head", true)).toBe(
      "/api/reviews/abc/content?path=big.json&side=head&force=true",
    );
  });

  it("builds the viewed url", () => {
    expect(urls.viewed("abc")).toBe("/api/reviews/abc/viewed");
  });

  it("builds the events url", () => {
    expect(urls.events("abc")).toBe("/api/events?review=abc");
  });

  it("encodes the review id", () => {
    expect(urls.review("a/b")).toBe("/api/reviews/a%2Fb");
  });
});

describe("api", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("sends same-origin credentials", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ paths: [] })));
    vi.stubGlobal("fetch", fetchMock);

    await api.getTree("abc");

    expect(fetchMock).toHaveBeenCalledWith(
      "/api/reviews/abc/tree",
      expect.objectContaining({ credentials: "same-origin" }),
    );
  });

  it("puts the viewed tick as json", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }));
    vi.stubGlobal("fetch", fetchMock);

    await api.setViewed("abc", "src/a.cs", true);

    expect(fetchMock).toHaveBeenCalledWith(
      "/api/reviews/abc/viewed",
      expect.objectContaining({
        method: "PUT",
        credentials: "same-origin",
        body: JSON.stringify({ path: "src/a.cs", viewed: true }),
      }),
    );
  });

  it("reads the error code of a rejected write", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue(new Response(JSON.stringify({ error: "review-closed" }), { status: 409 })),
    );

    const error = await api.send("abc").catch((e: unknown) => e);

    expect(error).toMatchObject({ status: 409, code: "review-closed" });
    expect(isReviewClosedError(error)).toBe(true);
  });

  it("keeps the server message of an invalid input", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue(new Response(JSON.stringify({ error: "invalid-lines", message: "Lines are outside the file." }), { status: 400 })),
    );

    await expect(
      api.createThread("abc", { file: "a.cs", side: "head", startLine: 9, endLine: 9, body: "x" }),
    ).rejects.toMatchObject({ code: "invalid-lines", message: "Lines are outside the file." });
  });

  it.each([
    ["creates a thread", () => api.createThread("abc", { file: "src/a.cs", side: "head", startLine: 40, endLine: 42, body: "Use a guard clause." }), "POST", "/api/reviews/abc/threads", { file: "src/a.cs", side: "head", startLine: 40, endLine: 42, body: "Use a guard clause." }],
    ["replies in a thread", () => api.reply("abc", "t_1", "Thanks"), "POST", "/api/reviews/abc/threads/t_1/comments", { body: "Thanks" }],
    ["edits a draft", () => api.editComment("abc", "c_1", "New text"), "PATCH", "/api/reviews/abc/comments/c_1", { body: "New text" }],
    ["resolves a thread", () => api.setResolved("abc", "t_1", true), "PUT", "/api/reviews/abc/threads/t_1/resolved", { resolved: true }],
    ["switches the review mode", () => api.setMode("abc", "committed"), "PUT", "/api/reviews/abc/mode", { mode: "committed" }],
    ["finishes with a human review request", () => api.finish("abc", { requestHumanReview: true }), "POST", "/api/reviews/abc/finish", { requestHumanReview: true }],
    ["finishes with a pull request request", () => api.finish("abc", { createPullRequest: true }), "POST", "/api/reviews/abc/finish", { createPullRequest: true }],
  ])("%s", async (_, call, method, url, body) => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({}), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    await call();

    expect(fetchMock).toHaveBeenCalledWith(url, expect.objectContaining({ method, body: JSON.stringify(body) }));
  });

  it.each([
    ["deletes a draft", () => api.deleteComment("abc", "c_1"), "DELETE", "/api/reviews/abc/comments/c_1"],
    ["sends the drafts", () => api.send("abc"), "POST", "/api/reviews/abc/send"],
    ["finishes", () => api.finish("abc"), "POST", "/api/reviews/abc/finish"],
  ])("%s with an empty body", async (_, call, method, url) => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(method === "DELETE" ? null : "{}", { status: method === "DELETE" ? 204 : 200 }));
    vi.stubGlobal("fetch", fetchMock);

    await call();

    expect(fetchMock).toHaveBeenCalledWith(url, expect.objectContaining({ method, body: undefined }));
  });

  it("reads the threads of the design's sample", async () => {
    const sample = {
      threads: [
        {
          id: "t_7f3a9c2b1d",
          source: "exocode",
          file: "src/a.cs",
          side: "head",
          startLine: 43,
          endLine: 45,
          anchor: { commit: "47be001c", file: "src/a.cs", startLine: 40, endLine: 42, code: "..." },
          outdated: false,
          resolved: false,
          comments: [
            {
              id: "c_19bd02e4aa",
              author: { kind: "developer", name: "You" },
              body: "Use a guard clause.",
              state: "sent",
              commit: "47be001c",
              createdAt: "2026-10-15T10:05:00Z",
              updatedAt: "2026-10-15T10:05:00Z",
            },
          ],
        },
      ],
    } satisfies ThreadList;
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(sample))));

    const result = await api.getThreads("abc");

    expect(result.threads[0]?.comments[0]?.author.kind).toBe("developer");
    expect(result.threads[0]?.endLine).toBe(45);
  });

  it("throws an ApiError with the status on failure", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("nope", { status: 404 })));

    await expect(api.getReview("missing")).rejects.toMatchObject({ status: 404 });
    await expect(api.getReview("missing")).rejects.toBeInstanceOf(ApiError);
  });
});
