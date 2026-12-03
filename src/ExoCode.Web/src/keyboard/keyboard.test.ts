// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { testAdoThread, testThread } from "../comments/testThreads";
import { isMac, shortcutFor, shortcutHelp } from "./shortcuts";
import { cursorFromView, stepThread, threadOrder } from "./threadNavigation";

const press = (key: string, options: { target?: EventTarget | null; ctrlKey?: boolean; altKey?: boolean; metaKey?: boolean; isComposing?: boolean } = {}) =>
  shortcutFor({ key, target: options.target ?? document.body, ctrlKey: false, altKey: false, metaKey: false, isComposing: false, ...options });

describe("reading a shortcut", () => {
  it("maps the single keys", () => {
    expect(["j", "k", "n", "p", "v", "c", "?"].map((key) => press(key))).toEqual([
      "nextFile",
      "previousFile",
      "nextThread",
      "previousThread",
      "toggleViewed",
      "comment",
      "help",
    ]);
  });

  it("ignores keys typed in a text area, an input, a select or editable content", () => {
    document.body.innerHTML = '<textarea></textarea><input /><select></select><div contenteditable="true"><span>x</span></div>';

    for (const selector of ["textarea", "input", "select", "[contenteditable] span"]) {
      expect(press("j", { target: document.querySelector(selector) })).toBeNull();
    }
  });

  it("leaves browser shortcuts alone", () => {
    expect(press("j", { ctrlKey: true })).toBeNull();
    expect(press("k", { metaKey: true })).toBeNull();
    expect(press("n", { altKey: true })).toBeNull();
  });

  it("ignores keys while an input method is composing", () => {
    expect(press("j", { isComposing: true })).toBeNull();
  });

  it("reads Esc outside text boxes and ignores other keys", () => {
    expect(press("Escape")).toBe("escape");
    expect(press("x")).toBeNull();
    expect(press("J")).toBeNull();
  });
});

describe("the save key", () => {
  it("is Cmd+Enter on macOS and Ctrl+Enter elsewhere", () => {
    expect(isMac({ platform: "MacIntel" })).toBe(true);
    expect(isMac({ platform: "", userAgentData: { platform: "macOS" } })).toBe(true);
    expect(isMac({ platform: "Win32" })).toBe(false);
    expect(shortcutHelp(true).some((h) => h.keys.includes("Cmd+Enter"))).toBe(true);
    expect(shortcutHelp(false).some((h) => h.keys.includes("Ctrl+Enter"))).toBe(true);
  });
});

describe("the thread order", () => {
  const files = ["src/a.cs", "src/b.cs", "src/c.cs"];

  it("goes by tree order, outdated threads first in a file, then by line", () => {
    const threads = [
      testThread("src/c.cs", "head", 5, 5, { id: "c5" }),
      testThread("src/a.cs", "head", 40, 40, { id: "a40" }),
      testThread("src/a.cs", "head", 30, 30, { id: "a-outdated", outdated: true }),
      testThread("src/a.cs", "base", 10, 12, { id: "a10" }),
    ];

    expect(threadOrder(threads, files).map((t) => t.id)).toEqual(["a-outdated", "a10", "a40", "c5"]);
  });

  it("skips resolved, folded, Pull Request tab and hidden threads", () => {
    const threads = [
      testThread("src/a.cs", "head", 1, 1, { id: "open" }),
      testThread("src/a.cs", "head", 2, 2, { id: "resolved", resolved: true }),
      { ...testAdoThread("src/a.cs", { line: 3, status: "fixed" }), id: "fixed" },
      { ...testAdoThread("src/a.cs", { line: 4 }), id: "active" },
      { ...testAdoThread(null), id: "pull-request-tab" },
      testThread("src/hidden.cs", "head", 1, 1, { id: "filtered" }),
    ];

    expect(threadOrder(threads, files).map((t) => t.id)).toEqual(["open", "active"]);
  });
});

describe("stepping through threads", () => {
  const files = ["src/a.cs", "src/b.cs", "src/c.cs"];
  const order = threadOrder(
    [
      testThread("src/a.cs", "head", 10, 10, { id: "a10" }),
      testThread("src/a.cs", "head", 40, 40, { id: "a40" }),
      testThread("src/c.cs", "head", 7, 7, { id: "c7" }),
    ],
    files,
  );

  it("goes to the first thread at or below the top of the view", () => {
    const cursor = cursorFromView(order, files, "src/a.cs", "a10");

    expect(order[stepThread(order, cursor, 1)!]!.id).toBe("a10");
  });

  it("goes to the next file's first thread after the last thread of the open file", () => {
    expect(order[stepThread(order, { at: 1 }, 1)!]!.id).toBe("c7");
    expect(order[stepThread(order, cursorFromView(order, files, "src/a.cs", null), 1)!]!.id).toBe("c7");
  });

  it("goes back from a file without threads to the previous file's last thread", () => {
    const cursor = cursorFromView(order, files, "src/b.cs", null);

    expect(order[stepThread(order, cursor, -1)!]!.id).toBe("a40");
    expect(order[stepThread(order, cursor, 1)!]!.id).toBe("c7");
  });

  it("does not move past either end", () => {
    expect(stepThread(order, { at: 2 }, 1)).toBeNull();
    expect(stepThread(order, { at: 0 }, -1)).toBeNull();
  });

  it("does not move when the only later thread is resolved", () => {
    const withResolved = threadOrder(
      [testThread("src/a.cs", "head", 10, 10, { id: "a10" }), testThread("src/a.cs", "head", 20, 20, { resolved: true })],
      files,
    );

    expect(stepThread(withResolved, { at: 0 }, 1)).toBeNull();
  });
});
