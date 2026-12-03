import { createContext, useContext } from "react";
import type { Side } from "../api/types";
import type { LineRange } from "../comments/threads";

/** Lines of a file the agent pointed at, from a link or the pointer bar. */
export interface Pointer extends LineRange {
  file: string;
}

// `note` comes from links made by older versions; it is cleared with the rest.
const pointerParams = ["lines", "side", "note"] as const;

/** `40` or `40-52` as a range of lines, or null when it is not one. */
export function parseLines(value: string | null): { startLine: number; endLine: number } | null {
  const match = value === null ? null : /^\s*(\d+)\s*(?:-\s*(\d+)\s*)?$/.exec(value);
  if (!match) return null;
  const startLine = Number(match[1]);
  const endLine = match[2] === undefined ? startLine : Number(match[2]);
  if (startLine < 1 || endLine < startLine) return null;
  return { startLine, endLine };
}

/** The pointer in an address's query, or null when it has no file or no valid `lines`. */
export function pointerFromSearch(search: string): Pointer | null {
  const params = new URLSearchParams(search);
  const file = params.get("file");
  const lines = parseLines(params.get("lines"));
  if (!file || lines === null) return null;
  const side: Side = params.get("side") === "base" ? "base" : "head";
  return { file, side, ...lines };
}

/** The same address without the pointer parameters; `file` and the rest stay. */
export function withoutPointer(href: string): string {
  const url = new URL(href);
  for (const name of pointerParams) url.searchParams.delete(name);
  return `${url.pathname}${url.search}${url.hash}`;
}

/** The address that points at a pointer's lines, on the current page. */
export function pointerHref(href: string, pointer: Pointer): string {
  const url = new URL(href);
  url.search = "";
  url.hash = "";
  url.searchParams.set("file", pointer.file);
  url.searchParams.set("lines", linesOf(pointer));
  url.searchParams.set("side", pointer.side);
  return `${url.pathname}${url.search}`;
}

export const samePointer = (a: Pointer | null, b: Pointer | null) =>
  a === b ||
  (a !== null && b !== null && a.file === b.file && a.side === b.side && a.startLine === b.startLine && a.endLine === b.endLine);

/** `40-52`, or `40` for one line. */
const linesOf = (pointer: Pointer) =>
  pointer.startLine === pointer.endLine ? `${pointer.startLine}` : `${pointer.startLine}-${pointer.endLine}`;

/** `src/a.cs:40-52`, or `src/a.cs:40` for one line. */
export const describePointer = (pointer: Pointer) => `${pointer.file}:${linesOf(pointer)}`;

/** The selector for the line number element of a line on a side, in the diff and in the code view. */
export function lineNumberSelector(side: Side, line: number): string {
  return side === "base"
    ? `.diff-line-old-num [data-line-num="${line}"], [data-line-old-num="${line}"]`
    : `.diff-line-new-num [data-line-num="${line}"], [data-line-new-num="${line}"]`;
}

const PointerContext = createContext<Pointer | null>(null);

/** The pointed lines the page shows, for the file views. */
export const PointerProvider = PointerContext.Provider;

export const useShownPointer = () => useContext(PointerContext);
