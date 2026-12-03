import type { DiffFile } from "@git-diff-view/file";
import { startTransition, useEffect, useMemo, useState } from "react";
import {
  createDiffFile,
  diffFileFromBundle,
  diffLineCount,
  workerLineThreshold,
  type DiffJobResult,
  type DiffSource,
} from "./diffBuild";

export interface BuiltDiff {
  file: DiffFile;
  /** False while a long diff shows without syntax colours. */
  highlighted: boolean;
}

let worker: Worker | null = null;
let workerBroken = false;
let nextJobId = 1;

function diffWorker(): Worker | null {
  if (workerBroken || typeof Worker === "undefined") return null;
  if (worker === null) {
    try {
      worker = new Worker(new URL("./diffWorker.ts", import.meta.url), { type: "module" });
    } catch {
      workerBroken = true;
      return null;
    }
  }
  return worker;
}

/** Starts the diff worker ahead of the first long diff, so that diff does not wait for it to load. */
export function warmDiffWorker(): void {
  diffWorker();
}

/**
 * How long the plain diff waits for the coloured one. Each render of a long diff costs seconds, so the
 * plain one shows only when colouring is slow enough to delay the text.
 */
const plainGraceMs = 1000;

/**
 * The diff file for `source`. Long diffs are built in a worker, which sends a plain build and then a
 * coloured one; short ones, and every diff where workers fail, are built here.
 */
export function useDiffFile(source: DiffSource): BuiltDiff | null {
  const { oldPath, newPath, oldContent, newContent, theme } = source;
  const stable = useMemo<DiffSource>(
    () => ({ oldPath, newPath, oldContent, newContent, theme }),
    [oldPath, newPath, oldContent, newContent, theme],
  );
  const target = useMemo(
    () => (diffLineCount(stable) > workerLineThreshold ? diffWorker() : null),
    [stable],
  );
  const local = useMemo<BuiltDiff | null>(
    () => (target === null ? { file: createDiffFile(stable, true), highlighted: true } : null),
    [stable, target],
  );
  const [remote, setRemote] = useState<{ source: DiffSource; built: BuiltDiff } | null>(null);
  const [failed, setFailed] = useState<DiffSource | null>(null);

  useEffect(() => {
    if (target === null) return;
    const id = nextJobId++;
    let plainTimer: number | undefined;
    const onMessage = (event: MessageEvent<DiffJobResult>) => {
      if (event.data.id !== id) return;
      const { bundle, highlighted } = event.data;
      const show = () => setRemote({ source: stable, built: { file: diffFileFromBundle(stable, bundle), highlighted } });
      if (!highlighted) {
        plainTimer = window.setTimeout(show, plainGraceMs);
        return;
      }
      window.clearTimeout(plainTimer);
      // Rendering a long diff takes seconds; as a transition it yields to scrolling and keys.
      startTransition(show);
    };
    const onError = () => {
      workerBroken = true;
      setFailed(stable);
    };
    target.addEventListener("message", onMessage);
    target.addEventListener("error", onError);
    target.postMessage({ id, source: stable });
    return () => {
      window.clearTimeout(plainTimer);
      target.removeEventListener("message", onMessage);
      target.removeEventListener("error", onError);
    };
  }, [stable, target]);

  const fallback = useMemo<BuiltDiff | null>(
    () => (failed === stable ? { file: createDiffFile(stable, true), highlighted: true } : null),
    [failed, stable],
  );

  if (local) return local;
  if (fallback) return fallback;
  return remote?.source === stable ? remote.built : null;
}
