// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { highlightCss, highlightRows, linePointFromElement, rangeFromTextSelection, selectRange } from "./lineSelection";

const all = () => true;

describe("selecting lines", () => {
  it("selects one line on a click", () => {
    expect(selectRange({ side: "head", line: 42 }, { side: "head", line: 42 }, all)).toEqual({
      side: "head",
      startLine: 42,
      endLine: 42,
    });
  });

  it("selects a range when dragging down", () => {
    expect(selectRange({ side: "head", line: 40 }, { side: "head", line: 45 }, all)).toEqual({
      side: "head",
      startLine: 40,
      endLine: 45,
    });
  });

  it("selects a range when dragging up", () => {
    expect(selectRange({ side: "base", line: 45 }, { side: "base", line: 40 }, all)).toEqual({
      side: "base",
      startLine: 40,
      endLine: 45,
    });
  });

  it("does not cross a folded gap", () => {
    const shown = (_: string, line: number) => line < 20 || line > 30;

    expect(selectRange({ side: "head", line: 15 }, { side: "head", line: 35 }, shown)).toEqual({
      side: "head",
      startLine: 15,
      endLine: 19,
    });
  });

  it("does not cross sides", () => {
    expect(selectRange({ side: "head", line: 10 }, { side: "base", line: 14 }, all)).toEqual({
      side: "head",
      startLine: 10,
      endLine: 10,
    });
  });
});

describe("highlight css", () => {
  it("is empty without rows", () => {
    expect(highlightCss("scope", [])).toBe("");
  });

  it("matches the cells of a split row on one side", () => {
    const css = highlightCss("scope", [{ row: 40, side: "new" }]);

    expect(css).toContain('#scope tr[data-line="40"] > td[data-side="new"]');
    expect(css).toContain('#scope tr[data-line="40"][data-side="new"] > td');
    expect(css).not.toContain(":has");
  });

  it("matches every cell of a unified or code row", () => {
    expect(highlightCss("scope", [{ row: 3, side: null }])).toContain('#scope tr[data-line="3"] > td {');
  });

  it("maps every line of the ranges and skips lines that are not rendered", () => {
    const rows = highlightRows(
      [
        { side: "head", startLine: 4, endLine: 6 },
        { side: "base", startLine: 9, endLine: 9 },
      ],
      (side, line) => (line === 5 ? null : { row: line * 10, side: side === "base" ? "old" : "new" }),
    );

    expect(rows).toEqual([
      { row: 40, side: "new" },
      { row: 60, side: "new" },
      { row: 90, side: "old" },
    ]);
  });
});

describe("mapping a text selection to lines", () => {
  const splitRow = (n: number) =>
    `<tr data-line="${n}"><td class="diff-line-old-num" data-side="old"><span data-line-num="${n - 2}">${n - 2}</span></td>` +
    `<td class="diff-line-old-content" data-side="old"><span id="old-${n}">old ${n}</span></td>` +
    `<td class="diff-line-new-num" data-side="new"><span data-line-num="${n}">${n}</span></td>` +
    `<td class="diff-line-new-content" data-side="new"><span id="new-${n}">new ${n}</span></td></tr>`;
  const split = `<table><tbody>${[40, 41, 42].map(splitRow).join("")}</tbody></table>`;

  const unifiedRow = (id: string, oldLine: number | null, newLine: number | null) =>
    `<tr><td class="diff-line-num"><div>` +
    (oldLine === null ? "<span></span>" : `<span data-line-old-num="${oldLine}">${oldLine}</span>`) +
    "<span></span>" +
    (newLine === null ? "<span></span>" : `<span data-line-new-num="${newLine}">${newLine}</span>`) +
    `</div></td><td class="diff-line-content"><span id="${id}">text</span></td></tr>`;
  const unified = `<table><tbody>${unifiedRow("u-context", 7, 8)}${unifiedRow("u-deleted", 8, null)}${unifiedRow("u-added", null, 9)}</tbody></table>`;

  const select = (html: string, anchorId: string, focusId: string) => {
    document.body.innerHTML = `<div id="root">${html}</div>`;
    const selection = window.getSelection()!;
    selection.removeAllRanges();
    selection.setBaseAndExtent(document.getElementById(anchorId)!.firstChild!, 0, document.getElementById(focusId)!.firstChild!, 2);
    return rangeFromTextSelection(selection, document.getElementById("root")!);
  };

  it("maps a selection across split rows to the lines on its side", () => {
    expect(select(split, "new-40", "new-42")).toEqual({ side: "head", startLine: 40, endLine: 42 });
    expect(select(split, "old-42", "old-41")).toEqual({ side: "base", startLine: 39, endLine: 40 });
  });

  it("uses the side of the anchor when the selection crosses sides", () => {
    expect(select(split, "old-40", "new-42")).toEqual({ side: "base", startLine: 38, endLine: 40 });
  });

  it("maps unified rows to the branch side, or the base side for a deleted line", () => {
    expect(select(unified, "u-context", "u-added")).toEqual({ side: "head", startLine: 8, endLine: 9 });
    expect(select(unified, "u-deleted", "u-deleted")).toEqual({ side: "base", startLine: 8, endLine: 8 });
  });

  it("is null for an empty selection or one outside the diff", () => {
    document.body.innerHTML = `<div id="root">${split}</div><p id="outside">text</p>`;
    const selection = window.getSelection()!;
    selection.removeAllRanges();
    expect(rangeFromTextSelection(selection, document.getElementById("root")!)).toBeNull();

    const outside = document.getElementById("outside")!.firstChild!;
    selection.setBaseAndExtent(outside, 0, outside, 3);
    expect(rangeFromTextSelection(selection, document.getElementById("root")!)).toBeNull();
  });
});

describe("reading a line number cell", () => {
  const render = (html: string) => {
    document.body.innerHTML = `<table><tbody>${html}</tbody></table>`;
    return (selector: string) => document.querySelector(selector);
  };

  it("reads a split view cell", () => {
    const q = render(
      '<tr data-side="old"><td class="diff-line-old-num"><span data-line-num="7">7</span></td></tr>' +
        '<tr data-side="new"><td class="diff-line-new-num"><span data-line-num="9">9</span></td></tr>',
    );

    expect(linePointFromElement(q(".diff-line-old-num span"))).toEqual({ side: "base", line: 7 });
    expect(linePointFromElement(q(".diff-line-new-num"))).toEqual({ side: "head", line: 9 });
  });

  it("reads the side under the pointer in a unified context line", () => {
    const q = render(
      '<tr><td class="diff-line-num"><div><span data-line-old-num="4">4</span><span class="gap"></span><span data-line-new-num="6">6</span></div></td></tr>',
    );

    expect(linePointFromElement(q("[data-line-old-num]"))).toEqual({ side: "base", line: 4 });
    expect(linePointFromElement(q("[data-line-new-num]"))).toEqual({ side: "head", line: 6 });
    expect(linePointFromElement(q(".gap"))).toEqual({ side: "head", line: 6 });
  });

  it("reads a deleted line in the unified view as the base side", () => {
    const q = render('<tr><td class="diff-line-num"><div><span data-line-old-num="12">12</span><span class="gap"></span></div></td></tr>');

    expect(linePointFromElement(q(".gap"))).toEqual({ side: "base", line: 12 });
  });

  it("ignores the add widget and code cells", () => {
    const q = render(
      '<tr data-side="new"><td class="diff-line-new-num"><div class="diff-add-widget-wrapper"><button>+</button></div><span data-line-num="3">3</span></td><td class="content">x</td></tr>',
    );

    expect(linePointFromElement(q("button"))).toBeNull();
    expect(linePointFromElement(q(".content"))).toBeNull();
  });
});
