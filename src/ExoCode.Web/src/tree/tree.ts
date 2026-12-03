import type { ReviewFile } from "../api/types";

export type TreeMode = "changed" | "repo";

export interface FileNode {
  kind: "file";
  name: string;
  path: string;
  change: ReviewFile | null;
}

export interface FolderNode {
  kind: "folder";
  /** Display name; joined folders read as `src/Orders/Handlers`. */
  name: string;
  path: string;
  children: TreeNode[];
  changedCount: number;
  viewedCount: number;
  /** True when any file below has uncommitted edits. */
  uncommitted: boolean;
}

export type TreeNode = FileNode | FolderNode;

export interface TreeEntry {
  path: string;
  change: ReviewFile | null;
}

/** Orders names case-insensitively by code unit, matching the server's file order. */
export function compareNames(a: string, b: string): number {
  const la = a.toLowerCase();
  const lb = b.toLowerCase();
  if (la !== lb) return la < lb ? -1 : 1;
  return a < b ? -1 : a > b ? 1 : 0;
}

/** The entries a tree shows: changed files, or every head file plus the changed ones (deleted files are not in head). */
export function entriesFor(mode: TreeMode, files: ReviewFile[], repoPaths: string[] | null): TreeEntry[] {
  const changes = new Map(files.map((f) => [f.path, f]));
  if (mode === "changed" || repoPaths === null) {
    return files.map((f) => ({ path: f.path, change: f }));
  }
  const paths = new Set(repoPaths);
  for (const f of files) paths.add(f.path);
  return [...paths].map((path) => ({ path, change: changes.get(path) ?? null }));
}

/**
 * Keeps entries whose path holds the query in any case or, for a CamelHumps query, whose file name matches it
 * or whose path holds it in the same case. `lowerPaths` holds each entry's path in lower case, so typing in the filter does not lower-case every path again.
 */
export function filterEntries(entries: TreeEntry[], query: string, lowerPaths?: string[]): TreeEntry[] {
  const trimmed = query.trim();
  const needle = trimmed.toLowerCase();
  if (needle === "") return entries;
  if (isCamelHumpsQuery(trimmed)) return entries.filter((e) => e.path.includes(trimmed) || matchesHumps(fileStem(e.path), needle));
  const lower = lowerPaths ?? entries.map((e) => e.path.toLowerCase());
  return entries.filter((_, i) => lower[i]!.includes(needle));
}

/** Only letters and digits, with a capital after the first character, such as CH or CrOH. */
const isCamelHumpsQuery = (query: string) => /^[A-Za-z0-9]+$/.test(query) && /[A-Z]/.test(query.slice(1));

/**
 * True when the name matches the lower-cased query as JetBrains Go to File does: the first letter starts a word, and
 * each next letter either follows the one before or starts a later word. CH matches CreateOrderHandler but not Cache.
 */
function matchesHumps(name: string, query: string): boolean {
  const n = name.length;
  const q = Array.from(query, (c) => c.charCodeAt(0));
  const codes = new Uint16Array(n);
  for (let j = 0; j < n; j++) codes[j] = asciiLower(name.charCodeAt(j));
  if (!hasInOrder(codes, q)) return false;
  const isStart = new Uint8Array(n);
  for (let j = 0; j < n; j++) isStart[j] = isWordStart(name, j) ? 1 : 0;

  // From the last query letter back: at[j] says the query from letter i on matches with letter i at j,
  // and fromHere[p] says it does with letter i at some word start at p or after.
  let at = new Uint8Array(n + 1);
  let fromHere = new Uint8Array(n + 2);
  let nextAt = new Uint8Array(n + 1);
  let nextFromHere = new Uint8Array(n + 2);
  for (let i = q.length - 1; i >= 0; i--) {
    [at, nextAt] = [nextAt, at];
    [fromHere, nextFromHere] = [nextFromHere, fromHere];
    const last = i === q.length - 1;
    let any = false;
    for (let j = 0; j < n; j++) {
      at[j] = codes[j] === q[i] && (last || nextAt[j + 1] === 1 || nextFromHere[j + 2] === 1) ? 1 : 0;
      any ||= at[j] === 1;
    }
    if (!any) return false;
    fromHere[n] = 0;
    for (let p = n - 1; p >= 0; p--) fromHere[p] = fromHere[p + 1] === 1 || (at[p] === 1 && isStart[p] === 1) ? 1 : 0;
  }
  return fromHere[0] === 1;
}

const asciiLower = (code: number) => (code >= 65 && code <= 90 ? code + 32 : code);

const kindOf = (code: number) => (code >= 65 && code <= 90 ? "upper" : code >= 97 && code <= 122 ? "lower" : code >= 48 && code <= 57 ? "digit" : "other");

/** True when a word starts at p, as in Create|Order|Handler, HTTP|Client, order|2|handler and create_|order. */
function isWordStart(name: string, p: number): boolean {
  const here = kindOf(name.charCodeAt(p));
  if (here === "other") return false;
  if (p === 0) return true;
  const before = kindOf(name.charCodeAt(p - 1));
  if (here === "upper") return before !== "upper" || kindOf(name.charCodeAt(p + 1)) === "lower";
  return before !== here && !(here === "lower" && before === "upper");
}

/** True when every query code appears in the codes, in order. */
function hasInOrder(codes: Uint16Array, query: number[]): boolean {
  let from = 0;
  for (const c of query) {
    from = codes.indexOf(c, from) + 1;
    if (from === 0) return false;
  }
  return true;
}

/** The file name without its extension, so "cs" in Handler.cs is not a word to match. */
function fileStem(path: string): string {
  const name = path.slice(path.lastIndexOf("/") + 1);
  const dot = name.lastIndexOf(".");
  return dot > 0 ? name.slice(0, dot) : name;
}

export function buildTree(entries: TreeEntry[]): FolderNode {
  const root: FolderNode = emptyFolder("", "");
  for (const entry of entries) {
    const parts = entry.path.split("/");
    let folder = root;
    for (let i = 0; i < parts.length - 1; i++) {
      const name = parts[i]!;
      let next = folder.children.find((c): c is FolderNode => c.kind === "folder" && c.name === name);
      if (!next) {
        next = emptyFolder(name, parts.slice(0, i + 1).join("/"));
        folder.children.push(next);
      }
      folder = next;
    }
    folder.children.push({ kind: "file", name: parts[parts.length - 1]!, path: entry.path, change: entry.change });
  }
  finish(root);
  return root;
}

function emptyFolder(name: string, path: string): FolderNode {
  return { kind: "folder", name, path, children: [], changedCount: 0, viewedCount: 0, uncommitted: false };
}

function finish(folder: FolderNode): void {
  folder.changedCount = 0;
  folder.viewedCount = 0;
  folder.uncommitted = false;
  for (const child of folder.children) {
    if (child.kind === "folder") {
      finish(child);
      folder.changedCount += child.changedCount;
      folder.viewedCount += child.viewedCount;
      folder.uncommitted ||= child.uncommitted;
    } else if (child.change) {
      folder.changedCount++;
      if (child.change.viewed) folder.viewedCount++;
      if (child.change.uncommitted === true) folder.uncommitted = true;
    }
  }
  folder.children.sort((a, b) => {
    if (a.kind !== b.kind) return a.kind === "folder" ? -1 : 1;
    return compareNames(a.name, b.name);
  });
}

/** Joins every folder whose only child is a folder into one row. The root is never joined. */
export function joinSingleChildFolders(root: FolderNode): FolderNode {
  return { ...root, children: root.children.map(joinNode) };
}

function joinNode(node: TreeNode): TreeNode {
  if (node.kind === "file") return node;
  let folder = node;
  while (folder.children.length === 1 && folder.children[0]!.kind === "folder") {
    const only = folder.children[0] as FolderNode;
    folder = { ...only, name: `${folder.name}/${only.name}` };
  }
  return { ...folder, children: folder.children.map(joinNode) };
}

export function makeTree(mode: TreeMode, files: ReviewFile[], repoPaths: string[] | null, query: string): FolderNode {
  return joinSingleChildFolders(buildTree(filterEntries(entriesFor(mode, files, repoPaths), query)));
}

export type TreeRow =
  | { kind: "folder"; node: FolderNode; depth: number; open: boolean }
  | { kind: "file"; node: FileNode; depth: number };

/** The rows the tree shows, top to bottom; `collapsed` is null while filtering, so every folder is open. */
export function flattenTree(root: FolderNode, collapsed: ReadonlySet<string> | null): TreeRow[] {
  const rows: TreeRow[] = [];
  const walk = (folder: FolderNode, depth: number) => {
    for (const child of folder.children) {
      if (child.kind === "file") {
        rows.push({ kind: "file", node: child, depth });
        continue;
      }
      const open = collapsed === null || !collapsed.has(child.path);
      rows.push({ kind: "folder", node: child, depth, open });
      if (open) walk(child, depth + 1);
    }
  };
  walk(root, 0);
  return rows;
}

/** Files in the order the tree shows them, ignoring collapsed folders. */
export function filesInTreeOrder(root: FolderNode): FileNode[] {
  const result: FileNode[] = [];
  const walk = (folder: FolderNode) => {
    for (const child of folder.children) {
      if (child.kind === "folder") walk(child);
      else result.push(child);
    }
  };
  walk(root);
  return result;
}

export function firstChangedFile(files: ReviewFile[]): string | null {
  return filesInTreeOrder(buildTree(entriesFor("changed", files, null)))[0]?.path ?? null;
}

/** Folder paths that hold the given file, so revealing it can expand them. */
export function ancestorPaths(path: string): string[] {
  const parts = path.split("/");
  return parts.slice(0, -1).map((_, i) => parts.slice(0, i + 1).join("/"));
}
