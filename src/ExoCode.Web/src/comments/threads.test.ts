import { describe, expect, it } from "vitest";
import { testAdoThread, testComment, testThread } from "./testThreads";
import {
  canResolve,
  commentCountsByFile,
  describeLines,
  draftCount,
  highlightRanges,
  isDraftOnly,
  lineCount,
  lineKey,
  placeThreads,
  threadPreview,
} from "./threads";

describe("placing threads in a file", () => {
  it("shows a range thread under its last line on its side", () => {
    const thread = testThread("src/a.cs", "head", 40, 45);

    const { placed, listed } = placeThreads([thread], "src/a.cs", { base: 50, head: 60 });

    expect(placed.get(lineKey("head", 45))).toEqual([thread]);
    expect(placed.has(lineKey("head", 40))).toBe(false);
    expect(listed).toEqual([]);
  });

  it("keeps base side threads on the base side", () => {
    const thread = testThread("src/a.cs", "base", 10);

    const { placed } = placeThreads([thread], "src/a.cs", { base: 20, head: 20 });

    expect(placed.get(lineKey("base", 10))).toEqual([thread]);
    expect(placed.has(lineKey("head", 10))).toBe(false);
  });

  it("lists outdated threads instead of placing them", () => {
    const thread = testThread("src/a.cs", "head", 40, 45, { outdated: true });

    const { placed, listed } = placeThreads([thread], "src/a.cs", { base: 50, head: 60 });

    expect(placed.size).toBe(0);
    expect(listed).toEqual([thread]);
  });

  it("lists threads whose side or lines the view does not show", () => {
    const pastEnd = testThread("src/a.cs", "head", 70);
    const noBase = testThread("src/a.cs", "base", 3);

    const { placed, listed } = placeThreads([pastEnd, noBase], "src/a.cs", { head: 60 });

    expect(placed.size).toBe(0);
    expect(listed).toEqual([pastEnd, noBase]);
  });

  it("ignores threads of other files", () => {
    const { placed, listed } = placeThreads([testThread("src/b.cs", "head", 1)], "src/a.cs", { head: 10 });

    expect(placed.size).toBe(0);
    expect(listed).toEqual([]);
  });

  it("orders threads on the same line oldest first", () => {
    const first = testThread("src/a.cs", "head", 5);
    const second = testThread("src/a.cs", "head", 3, 5);

    const { placed } = placeThreads([second, first], "src/a.cs", { head: 10 });

    expect(placed.get(lineKey("head", 5))).toEqual([first, second]);
  });

  it("highlights the lines of open placed threads only", () => {
    const open = testThread("src/a.cs", "head", 40, 45);
    const resolved = testThread("src/a.cs", "head", 10, 12, { resolved: true });
    const { placed } = placeThreads([open, resolved], "src/a.cs", { head: 60 });

    expect(highlightRanges(placed)).toEqual([{ side: "head", startLine: 40, endLine: 45 }]);
  });
});

describe("drafts", () => {
  it("counts every draft in the review", () => {
    const threads = [
      testThread("src/a.cs", "head", 1, 1, { states: ["draft"] }),
      testThread("src/a.cs", "head", 5, 5, { states: ["sent", "draft"] }),
      testThread("src/b.cs", "head", 2, 2, { states: ["draft"] }),
      testThread("src/b.cs", "head", 9, 9, { states: ["sent"] }),
    ];

    expect(draftCount(threads)).toBe(3);
  });

  it("has nothing to send without drafts", () => {
    expect(draftCount([testThread("src/a.cs", "head", 1)])).toBe(0);
    expect(draftCount([])).toBe(0);
  });

  it("does not let a thread with only drafts be resolved", () => {
    const draftOnly = testThread("src/a.cs", "head", 1, 1, { states: ["draft"] });

    expect(isDraftOnly(draftOnly)).toBe(true);
    expect(canResolve(draftOnly)).toBe(false);
  });

  it("lets a thread with a sent comment be resolved", () => {
    expect(canResolve(testThread("src/a.cs", "head", 1, 1, { states: ["sent", "draft"] }))).toBe(true);
  });

  it("lets an Azure DevOps thread be resolved locally without a sent comment", () => {
    expect(canResolve(testAdoThread("src/a.cs", { line: 1 }))).toBe(true);
  });
});

describe("comment counts per file", () => {
  it("counts open threads and marks drafts", () => {
    const threads = [
      testThread("src/a.cs", "head", 1),
      testThread("src/a.cs", "head", 5, 5, { resolved: true }),
      testThread("src/a.cs", "base", 7, 7, { states: ["draft"] }),
      testThread("src/b.cs", "head", 1, 1, { resolved: true }),
    ];

    const counts = commentCountsByFile(threads);

    expect(counts.get("src/a.cs")).toEqual({ openThreads: 2, prThreads: 0, agentItems: 0, hasDrafts: true, hasUnsaved: false });
    expect(counts.get("src/b.cs")).toEqual({ openThreads: 0, prThreads: 0, agentItems: 0, hasDrafts: false, hasUnsaved: false });
    expect(counts.has("src/c.cs")).toBe(false);
  });

  it("counts Azure DevOps threads, except those closed in Azure DevOps", () => {
    const threads = [
      testAdoThread("src/a.cs", { line: 1, status: "active" }),
      testAdoThread("src/a.cs", { line: 2, status: "pending" }),
      testAdoThread("src/a.cs", { line: 3, status: "fixed" }),
      testAdoThread("src/a.cs", { line: 4, status: "byDesign" }),
      testAdoThread("src/a.cs", { status: "active" }),
      testAdoThread(null),
    ];

    expect(commentCountsByFile(threads).get("src/a.cs")).toEqual({ openThreads: 0, prThreads: 3, agentItems: 0, hasDrafts: false, hasUnsaved: false });
  });

  it("counts the explanation steps and the open threads the agent replied in", () => {
    const replied = testThread("src/a.cs", "head", 1);
    replied.comments.push({ ...replied.comments[0]!, id: "c_agent", author: { kind: "agent", name: "Agent" } });
    const threads = [replied, testThread("src/a.cs", "head", 5)];

    const counts = commentCountsByFile(threads, [{ file: "src/a.cs" }, { file: "src/c.cs" }]);

    expect(counts.get("src/a.cs")).toEqual({ openThreads: 2, prThreads: 0, agentItems: 2, hasDrafts: false, hasUnsaved: false });
    expect(counts.get("src/c.cs")).toEqual({ openThreads: 0, prThreads: 0, agentItems: 1, hasDrafts: false, hasUnsaved: false });
  });
});

describe("text helpers", () => {
  it("previews a folded thread with its first 80 characters", () => {
    const thread = testThread("src/a.cs", "head", 1);
    thread.comments = [testComment({ body: `${"word ".repeat(30)}\nend` })];

    const preview = threadPreview(thread);

    expect(preview).toHaveLength(80);
    expect(preview.endsWith("…")).toBe(true);
    expect(preview).not.toContain("\n");
  });

  it("keeps a short first comment whole", () => {
    const thread = testThread("src/a.cs", "head", 1);
    thread.comments = [testComment({ body: "Short." })];

    expect(threadPreview(thread)).toBe("Short.");
  });

  it("describes one line and a range", () => {
    expect(describeLines(42, 42)).toBe("line 42");
    expect(describeLines(40, 45)).toBe("lines 40-45");
  });

  it("counts lines without the final newline", () => {
    expect(lineCount("")).toBe(0);
    expect(lineCount("a")).toBe(1);
    expect(lineCount("a\nb\n")).toBe(2);
    expect(lineCount("a\n\nb")).toBe(3);
  });
});
