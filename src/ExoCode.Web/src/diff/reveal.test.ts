import { checkCurrentLineIsHidden, getCurrentComposeLength, SplitSide, type DiffFile } from "@git-diff-view/file";
import { describe, expect, it } from "vitest";
import { createDiffFile } from "./diffBuild";
import { revealLines, type DiffMode } from "./reveal";

/** 400 lines with a change on lines 100 and 300, so lines 104 to 296 are folded. */
function source() {
  const lines = Array.from({ length: 400 }, (_, i) => `line ${i + 1}`);
  const changed = lines.map((l, i) => (i === 99 || i === 299 ? `${l} changed` : l));
  return { oldPath: "a.txt", newPath: "a.txt", oldContent: `${lines.join("\n")}\n`, newContent: `${changed.join("\n")}\n`, theme: "light" as const };
}

const shown = (file: DiffFile, mode: DiffMode, line: number) => {
  const hidden = checkCurrentLineIsHidden(file, line, SplitSide.new);
  return !(mode === "split" ? hidden.split : hidden.unified);
};

const shownLines = (file: DiffFile, mode: DiffMode) =>
  Array.from({ length: 400 }, (_, i) => i + 1).filter((line) => shown(file, mode, line));

describe.each<DiffMode>(["split", "unified"])("revealing folded lines in the %s view", (mode) => {
  it("unfolds the line and its context without unfolding the whole gap", () => {
    const file = createDiffFile(source(), false);
    expect(shown(file, mode, 150)).toBe(false);

    const changed = revealLines(file, mode, [{ side: "head", line: 150 }]);

    expect(changed).toBe(true);
    for (const line of [147, 150, 153]) expect(shown(file, mode, line)).toBe(true);
    expect(shown(file, mode, 250)).toBe(false);
    expect(shownLines(file, mode).length).toBeLessThan(100);
  });

  it("unfolds from the bottom edge for a line near the next change", () => {
    const file = createDiffFile(source(), false);

    revealLines(file, mode, [{ side: "head", line: 280 }]);

    expect(shown(file, mode, 280)).toBe(true);
    expect(shown(file, mode, 150)).toBe(false);
  });

  it("unfolds lines in the trailing gap", () => {
    const file = createDiffFile(source(), false);

    revealLines(file, mode, [{ side: "head", line: 390 }]);

    expect(shown(file, mode, 390)).toBe(true);
  });

  it("leaves shown lines and the expansion step alone", () => {
    const file = createDiffFile(source(), false);
    const step = getCurrentComposeLength();

    expect(revealLines(file, mode, [{ side: "head", line: 100 }])).toBe(false);
    revealLines(file, mode, [{ side: "head", line: 200 }]);

    expect(getCurrentComposeLength()).toBe(step);
  });
});
