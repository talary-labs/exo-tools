import { DiffFile, generateDiffFile } from "@git-diff-view/file";
import { lineCount } from "../comments/threads";
import { registerHelm } from "../lib/helmHighlightJs";
import { languageFor } from "../lib/languages";

registerHelm();

export interface DiffSource {
  oldPath: string;
  newPath: string;
  oldContent: string;
  newContent: string;
  theme: "light" | "dark";
}

export type DiffBundle = ReturnType<DiffFile["getBundle"]>;

/** Diffs longer than this are built off the main thread. */
export const workerLineThreshold = 1500;

export const diffLineCount = (source: DiffSource) => Math.max(lineCount(source.oldContent), lineCount(source.newContent));

/** A diff file with split and unified lines built, with syntax colours when `highlight` is set. */
export function createDiffFile(source: DiffSource, highlight: boolean): DiffFile {
  const file = generateDiffFile(
    source.oldPath,
    source.oldContent,
    source.newPath,
    source.newContent,
    languageFor(source.oldPath).diff,
    languageFor(source.newPath).diff,
  );
  file.initTheme(source.theme);
  if (highlight) file.init();
  else file.initRaw();
  file.buildSplitDiffLines();
  file.buildUnifiedDiffLines();
  return file;
}

/** Rebuilds on this thread a diff file that was built elsewhere and passed as a bundle. */
export function diffFileFromBundle(source: DiffSource, bundle: DiffBundle): DiffFile {
  return DiffFile.createInstance(
    {
      oldFile: { fileName: source.oldPath, content: source.oldContent, fileLang: languageFor(source.oldPath).diff },
      newFile: { fileName: source.newPath, content: source.newContent, fileLang: languageFor(source.newPath).diff },
    },
    bundle,
  );
}

export interface DiffJob {
  id: number;
  source: DiffSource;
}

export interface DiffJobResult {
  id: number;
  highlighted: boolean;
  bundle: DiffBundle;
}

/** Posts the plain bundle first so the text shows early, then the highlighted one. */
export function runDiffJob(job: DiffJob, post: (result: DiffJobResult) => void): void {
  post({ id: job.id, highlighted: false, bundle: createDiffFile(job.source, false).getBundle() });
  post({ id: job.id, highlighted: true, bundle: createDiffFile(job.source, true).getBundle() });
}
