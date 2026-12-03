import { describe, expect, it } from "vitest";
import type { Explanation } from "../api/types";
import { placedSteps } from "../explanations/explanations";
import { describePointer, lineNumberSelector, parseLines, pointerFromSearch, pointerHref, withoutPointer } from "./pointer";

describe("parseLines", () => {
  it.each([
    ["40", { startLine: 40, endLine: 40 }],
    ["40-52", { startLine: 40, endLine: 52 }],
    [" 7 - 9 ", { startLine: 7, endLine: 9 }],
  ])("reads %j", (value, expected) => {
    expect(parseLines(value)).toEqual(expected);
  });

  it.each([null, "", "0", "52-40", "a-b", "4-", "-4", "1-2-3"])("refuses %j", (value) => {
    expect(parseLines(value)).toBeNull();
  });
});

describe("pointerFromSearch", () => {
  it("reads the file, lines and side, and ignores an old note", () => {
    expect(pointerFromSearch("?file=src/a.cs&lines=40-52&side=base&note=n_3")).toEqual({
      file: "src/a.cs",
      side: "base",
      startLine: 40,
      endLine: 52,
    });
  });

  it("defaults to the branch side", () => {
    expect(pointerFromSearch("?file=src%2Fa.cs&lines=7")).toEqual({ file: "src/a.cs", side: "head", startLine: 7, endLine: 7 });
  });

  it("is null without a file or valid lines", () => {
    expect(pointerFromSearch("?lines=7")).toBeNull();
    expect(pointerFromSearch("?file=src/a.cs")).toBeNull();
    expect(pointerFromSearch("?file=src/a.cs&lines=x")).toBeNull();
  });
});

describe("addresses", () => {
  it("drops the pointer and an old note, and keeps the file", () => {
    expect(withoutPointer("http://127.0.0.1:5000/reviews/abc?file=src%2Fa.cs&lines=4-5&side=head&note=n_1")).toBe(
      "/reviews/abc?file=src%2Fa.cs",
    );
  });

  it("builds a pointer's link on the current page", () => {
    const href = pointerHref("http://127.0.0.1:5000/reviews/abc?file=other.cs#x", { file: "src/a b.cs", side: "head", startLine: 40, endLine: 52 });
    expect(href).toBe("/reviews/abc?file=src%2Fa+b.cs&lines=40-52&side=head");
    expect(pointerFromSearch(href.slice(href.indexOf("?")))).toEqual({ file: "src/a b.cs", side: "head", startLine: 40, endLine: 52 });
  });

  it("writes a single line as one number", () => {
    expect(pointerHref("http://localhost/reviews/abc", { file: "a.cs", side: "head", startLine: 9, endLine: 9 })).toContain("lines=9&");
    expect(describePointer({ file: "a.cs", side: "head", startLine: 9, endLine: 9 })).toBe("a.cs:9");
    expect(describePointer({ file: "a.cs", side: "head", startLine: 9, endLine: 12 })).toBe("a.cs:9-12");
  });
});

const explanation = (id: string, createdAt: string, threadId: string | null = null): Explanation => ({
  id,
  title: `Title ${id}`,
  summary: "Summary",
  createdAt,
  steps: [
    { index: 0, file: "a.cs", side: "head", startLine: 1, endLine: 2, note: "First", code: "x", changed: false, threadId },
    { index: 1, file: "b.cs", side: "head", startLine: 3, endLine: 3, note: "Second", code: "y", changed: false, threadId: null },
  ],
});

it("places only the steps no thread answered", () => {
  const placed = placedSteps([explanation("x_1", "2026-10-15T10:00:00Z", "t_1")]);
  expect(placed.map((p) => [p.explanationId, p.title, p.step.note])).toEqual([["x_1", "Title x_1", "Second"]]);
});

it("finds line numbers on either side", () => {
  expect(lineNumberSelector("head", 4)).toContain('.diff-line-new-num [data-line-num="4"]');
  expect(lineNumberSelector("base", 4)).toContain('[data-line-old-num="4"]');
});
