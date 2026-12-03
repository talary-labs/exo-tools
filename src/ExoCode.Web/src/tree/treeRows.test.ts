import { describe, expect, it } from "vitest";
import type { ReviewFile } from "../api/types";
import { buildTree, entriesFor, filterEntries, flattenTree, joinSingleChildFolders, makeTree } from "./tree";

const file = (path: string): ReviewFile => ({
  path,
  oldPath: null,
  status: "modified",
  binary: false,
  large: false,
  baseBlob: "b",
  headBlob: "h",
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
});

const manyPaths = (count: number) =>
  Array.from({ length: count }, (_, i) => `src/Module${String(i % 50).padStart(2, "0")}/Area${i % 7}/File${String(i).padStart(5, "0")}.cs`);

const describeRows = (rows: ReturnType<typeof flattenTree>) =>
  rows.map((r) => `${"  ".repeat(r.depth)}${r.kind === "folder" ? `${r.open ? "v" : ">"} ${r.node.name}` : r.node.name}`);

describe("tree rows", () => {
  const tree = makeTree("changed", [file("src/a/x.cs"), file("src/a/y.cs"), file("src/b/z.cs"), file("README.md")], null, "");

  it("lists folders and files top to bottom with their depth", () => {
    expect(describeRows(flattenTree(tree, new Set()))).toEqual(["v src", "  v a", "    x.cs", "    y.cs", "  v b", "    z.cs", "README.md"]);
  });

  it("leaves out the contents of collapsed folders", () => {
    expect(describeRows(flattenTree(tree, new Set(["src/a"])))).toEqual(["v src", "  > a", "  v b", "    z.cs", "README.md"]);
  });

  it("opens every folder while filtering", () => {
    expect(flattenTree(tree, null).filter((r) => r.kind === "folder").every((r) => r.kind === "folder" && r.open)).toBe(true);
  });

  it("filters with lower-cased paths given once", () => {
    const entries = entriesFor("changed", [file("src/Alpha.cs"), file("src/beta.cs")], null);
    const lower = entries.map((e) => e.path.toLowerCase());

    expect(filterEntries(entries, "alpha", lower).map((e) => e.path)).toEqual(["src/Alpha.cs"]);
  });

  it("filters 20,000 eight-word names with a long, nearly matching CamelHumps query in under 200 ms", () => {
    const words = "CreateOrderRefundPaymentHandlerServiceTestsFactory";
    const entries = entriesFor("changed", manyPaths(20_000).map((path) => file(path.replace("File", words))), null);
    const lower = entries.map((e) => e.path.toLowerCase());
    const started = performance.now();

    expect(filterEntries(entries, "CrOrRePaHaSeTeX", lower)).toEqual([]);

    expect(performance.now() - started).toBeLessThan(200);
  });

  it("filters a name of 2,000 characters with a nearly matching CamelHumps query in under 50 ms", () => {
    const entries = entriesFor("changed", [file(`src/${"Aa".repeat(1_000)}Xb.cs`)], null);
    const started = performance.now();

    expect(filterEntries(entries, `${"A".repeat(30)}B`)).toEqual([]);

    expect(performance.now() - started).toBeLessThan(50);
  });

  it("builds the rows for 20,000 paths in under 200 ms", () => {
    const files = manyPaths(20_000).map(file);
    const started = performance.now();

    const entries = entriesFor("changed", files, null);
    const rows = flattenTree(joinSingleChildFolders(buildTree(entries)), new Set());

    expect(performance.now() - started).toBeLessThan(200);
    expect(rows.filter((r) => r.kind === "file")).toHaveLength(20_000);
  });
});
