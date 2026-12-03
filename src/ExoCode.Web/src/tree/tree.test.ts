import { describe, expect, it } from "vitest";
import type { FileStatus, ReviewFile } from "../api/types";
import {
  ancestorPaths,
  buildTree,
  entriesFor,
  filesInTreeOrder,
  filterEntries,
  firstChangedFile,
  makeTree,
  type FolderNode,
  type TreeNode,
} from "./tree";

function file(path: string, viewed = false, status: FileStatus = "modified"): ReviewFile {
  return { path, oldPath: null, status, binary: false, large: false, baseBlob: "b", headBlob: "h", viewed, openThreads: 0, hasDrafts: false };
}

function folder(node: TreeNode | undefined): FolderNode {
  if (!node || node.kind !== "folder") throw new Error("expected a folder");
  return node;
}

const names = (node: FolderNode) => node.children.map((c) => c.name);

describe("changed files only", () => {
  it("shows only changed files and the folders that hold them", () => {
    const tree = makeTree("changed", [file("src/a.cs"), file("README.md")], ["src/a.cs", "src/b.cs", "README.md"], "");

    expect(filesInTreeOrder(tree).map((f) => f.path)).toEqual(["src/a.cs", "README.md"]);
  });

  it("keeps each file's kind of change", () => {
    const tree = makeTree("changed", [file("a.cs", false, "added"), file("b.cs", false, "deleted")], null, "");

    expect(filesInTreeOrder(tree).map((f) => f.change?.status)).toEqual(["added", "deleted"]);
  });

  it("sorts folders before files, ignoring case", () => {
    const tree = buildTree(entriesFor("changed", [file("b.cs"), file("Zeta/x.cs"), file("A.cs"), file("alpha/y.cs")], null));

    expect(names(tree)).toEqual(["alpha", "Zeta", "A.cs", "b.cs"]);
  });
});

describe("single-child folders", () => {
  it("joins a chain of single-child folders into one row", () => {
    const tree = makeTree("changed", [file("src/Orders/Handlers/A.cs"), file("src/Orders/Handlers/B.cs")], null, "");

    expect(names(tree)).toEqual(["src/Orders/Handlers"]);
    expect(names(folder(tree.children[0]))).toEqual(["A.cs", "B.cs"]);
  });

  it("does not join a folder that also holds files", () => {
    const tree = makeTree("changed", [file("src/Program.cs"), file("src/Orders/Handlers/A.cs")], null, "");

    const src = folder(tree.children[0]);
    expect(src.name).toBe("src");
    expect(names(src)).toEqual(["Orders/Handlers", "Program.cs"]);
  });

  it("does not join a folder with two sub folders", () => {
    const tree = makeTree("changed", [file("src/a/x.cs"), file("src/b/y.cs")], null, "");

    expect(names(folder(tree.children[0]))).toEqual(["a", "b"]);
  });

  it("keeps the full path on a joined folder", () => {
    const tree = makeTree("changed", [file("src/Orders/Handlers/A.cs")], null, "");

    expect(folder(tree.children[0]).path).toBe("src/Orders/Handlers");
  });
});

describe("whole repo", () => {
  it("shows every file in the branch and marks the changed ones", () => {
    const tree = makeTree("repo", [file("src/a.cs")], ["README.md", "src/a.cs", "src/b.cs"], "");

    const files = filesInTreeOrder(tree);
    expect(files.map((f) => f.path)).toEqual(["src/a.cs", "src/b.cs", "README.md"]);
    expect(files.map((f) => f.change !== null)).toEqual([true, false, false]);
  });

  it("marks the folders that hold changed files", () => {
    const tree = makeTree("repo", [file("src/a.cs")], ["docs/x.md", "src/a.cs", "README.md"], "");

    const [docs, src] = [folder(tree.children[0]), folder(tree.children[1])];
    expect(docs.changedCount).toBe(0);
    expect(src.changedCount).toBe(1);
  });

  it("includes deleted files, which are not in the branch tip", () => {
    const tree = makeTree("repo", [file("old.cs", false, "deleted")], ["README.md"], "");

    expect(filesInTreeOrder(tree).map((f) => f.path)).toEqual(["old.cs", "README.md"]);
  });

  it("falls back to changed files while the repo listing is not loaded", () => {
    expect(entriesFor("repo", [file("a.cs")], null).map((e) => e.path)).toEqual(["a.cs"]);
  });
});

describe("filter", () => {
  const files = [file("src/Orders/Handlers/CreateHandler.cs"), file("src/Orders/OrderService.cs"), file("docs/handler-notes.md")];

  it("keeps files whose full path contains the text, ignoring case", () => {
    const paths = filterEntries(entriesFor("changed", files, null), "Handler").map((e) => e.path);

    expect(paths).toEqual(["src/Orders/Handlers/CreateHandler.cs", "docs/handler-notes.md"]);
  });

  it("matches folder names in the path", () => {
    const paths = filterEntries(entriesFor("changed", files, null), "orders/").map((e) => e.path);

    expect(paths).toEqual(["src/Orders/Handlers/CreateHandler.cs", "src/Orders/OrderService.cs"]);
  });

  it("matches capitals to the starts of words in the file name", () => {
    const humps = [file("src/CreateOrderHandler.cs"), file("src/RefundCreatedHandler.cs"), file("src/Cache.cs"), file("src/HttpClientFactory.cs")];
    const match = (query: string) => filterEntries(entriesFor("changed", humps, null), query).map((e) => e.path);

    expect(match("CH")).toEqual(["src/CreateOrderHandler.cs", "src/RefundCreatedHandler.cs"]);
    expect(match("CrOH")).toEqual(["src/CreateOrderHandler.cs"]);
    expect(match("HCF")).toEqual(["src/HttpClientFactory.cs"]);
    expect(match("HC")).toEqual(["src/HttpClientFactory.cs"]);
    expect(match("ch")).toEqual(["src/Cache.cs"]);
    expect(match("Cache")).toEqual(["src/Cache.cs"]);
  });

  it("finds word starts at digits, acronyms, lower-case starts and separators", () => {
    const names = [file("src/Order2Handler.cs"), file("src/HTTPClient.cs"), file("src/createOrder.ts"), file("src/create_order-handler.py")];
    const match = (query: string) => filterEntries(entriesFor("changed", names, null), query).map((e) => e.path);

    expect(match("O2H")).toEqual(["src/Order2Handler.cs"]);
    expect(match("HC")).toEqual(["src/HTTPClient.cs"]);
    expect(match("cO")).toEqual(["src/createOrder.ts", "src/create_order-handler.py"]);
    expect(match("COH")).toEqual(["src/create_order-handler.py"]);
  });

  it("also keeps paths that hold a CamelHumps query as typed", () => {
    const names = [file("README.md"), file("src/HTTPClient.cs"), file("src/OrderService/Api.cs"), file("src/Readme.cs")];
    const match = (query: string) => filterEntries(entriesFor("changed", names, null), query).map((e) => e.path);

    expect(match("README")).toEqual(["README.md", "src/Readme.cs"]);
    expect(match("HTTP")).toEqual(["src/HTTPClient.cs"]);
    expect(match("OrderService")).toEqual(["src/OrderService/Api.cs"]);
    expect(match("readme")).toEqual(["README.md", "src/Readme.cs"]);
  });

  it("lets each letter follow the one before or start a later word, as JetBrains Go to File does", () => {
    const names = [file("src/Alpha.cs"), file("src/HttpClient.cs"), file("src/Cache.cs")];
    const match = (query: string) => filterEntries(entriesFor("changed", names, null), query).map((e) => e.path);

    expect(match("ALPHA")).toEqual(["src/Alpha.cs"]);
    expect(match("HTTP")).toEqual(["src/HttpClient.cs"]);
    expect(match("CH")).toEqual([]);
    expect(match("AlC")).toEqual([]);
  });

  it("keeps the positions of letters that grow when lower-cased", () => {
    expect(filterEntries(entriesFor("changed", [file("src/İOrderHandler.cs")], null), "OH")).toHaveLength(1);
  });

  it("matches CamelHumps in the file name only, not in folders", () => {
    const paths = filterEntries(entriesFor("changed", [file("Create/Handler.cs"), file("Order/Handler.cs")], null), "CH").map((e) => e.path);

    expect(paths).toEqual([]);
  });

  it("keeps everything for an empty filter", () => {
    expect(filterEntries(entriesFor("changed", files, null), "  ")).toHaveLength(3);
  });

  it("drops folders left empty by the filter", () => {
    const tree = makeTree("changed", files, null, "notes");

    expect(names(tree)).toEqual(["docs"]);
  });
});

describe("folder progress", () => {
  it("counts viewed and changed files under a folder", () => {
    const tree = makeTree(
      "changed",
      [file("src/a.cs", true), file("src/b.cs"), file("src/c.cs"), file("src/d.cs"), file("README.md", true)],
      null,
      "",
    );

    const src = folder(tree.children[0]);
    expect([src.viewedCount, src.changedCount]).toEqual([1, 4]);
    expect([tree.viewedCount, tree.changedCount]).toEqual([2, 5]);
  });

  it("adds sub folder counts to the parent", () => {
    const tree = makeTree("changed", [file("src/x/a.cs", true), file("src/y/b.cs", true), file("src/c.cs")], null, "");

    const src = folder(tree.children[0]);
    expect([src.viewedCount, src.changedCount]).toEqual([2, 3]);
  });

  it("does not count unchanged files in whole-repo mode", () => {
    const tree = makeTree("repo", [file("src/a.cs", true)], ["src/a.cs", "src/b.cs", "src/c.cs"], "");

    const src = folder(tree.children[0]);
    expect([src.viewedCount, src.changedCount]).toEqual([1, 1]);
  });
});

describe("first changed file", () => {
  it("is the first changed file in tree order, folders first", () => {
    expect(firstChangedFile([file("README.md"), file("src/z.cs"), file("src/a/b.cs")])).toBe("src/a/b.cs");
  });

  it("is null when nothing changed", () => {
    expect(firstChangedFile([])).toBeNull();
  });
});

describe("ancestor paths", () => {
  it("lists every folder above the file", () => {
    expect(ancestorPaths("src/Orders/Handlers/A.cs")).toEqual(["src", "src/Orders", "src/Orders/Handlers"]);
  });

  it("is empty for a root file", () => {
    expect(ancestorPaths("README.md")).toEqual([]);
  });
});
