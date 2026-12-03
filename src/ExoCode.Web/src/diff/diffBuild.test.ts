import type { DiffFile } from "@git-diff-view/file";
import { describe, expect, it } from "vitest";
import { createDiffFile, diffFileFromBundle, runDiffJob, type DiffJobResult, type DiffSource } from "./diffBuild";

const base = Array.from({ length: 1800 }, (_, i) => `    public static int Map${i}(int value) => value * ${i + 1};`);
const head = base.map((line, i) => (i % 40 === 0 ? line.replace("value *", "checked(value) *") : line)).filter((_, i) => i !== 900);
const source: DiffSource = {
  oldPath: "src/BigMapper.cs",
  newPath: "src/BigMapper.cs",
  oldContent: `${base.join("\n")}\n`,
  newContent: `${[...head, "// added"].join("\n")}\n`,
  theme: "light",
};

const splitLines = (file: DiffFile) =>
  Array.from({ length: file.splitLineLength }, (_, i) => {
    const left = file.getSplitLeftLine(i);
    const right = file.getSplitRightLine(i);
    return [left.lineNumber, left.value, left.isHidden, right.lineNumber, right.value, right.isHidden];
  });

const unifiedLines = (file: DiffFile) =>
  Array.from({ length: file.unifiedLineLength }, (_, i) => {
    const line = file.getUnifiedLine(i);
    return [line.oldLineNumber, line.newLineNumber, line.value, line.isHidden];
  });

function workerResults(): DiffJobResult[] {
  const results: DiffJobResult[] = [];
  runDiffJob({ id: 7, source }, (result) => results.push(structuredClone(result)));
  return results;
}

describe("building a diff in a worker", () => {
  it("posts the plain diff first and then the highlighted one", () => {
    const results = workerResults();

    expect(results.map((r) => [r.id, r.highlighted])).toEqual([
      [7, false],
      [7, true],
    ]);
  });

  it("gives the same lines as the main thread", () => {
    const main = createDiffFile(source, true);

    for (const result of workerResults()) {
      const rebuilt = diffFileFromBundle(source, result.bundle);
      expect(splitLines(rebuilt)).toEqual(splitLines(main));
      expect(unifiedLines(rebuilt)).toEqual(unifiedLines(main));
    }
  });

  it("runs the syntax pass only for the highlighted bundle", () => {
    const [plain, highlighted] = workerResults();

    expect(plain!.bundle.hasInitSyntax).toBe(false);
    expect(highlighted!.bundle.hasInitSyntax).toBe(true);
    expect(diffFileFromBundle(source, highlighted!.bundle).getNewSyntaxLine(1)).toBeDefined();
  });

  it("expands folded lines on a rebuilt diff", () => {
    const rebuilt = diffFileFromBundle(source, workerResults()[1]!.bundle);

    rebuilt.onAllExpand("split");

    expect(splitLines(rebuilt).every((line) => !line[2] && !line[5])).toBe(true);
  });
});
