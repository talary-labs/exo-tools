import { api } from "./client";
import type { FileContent, FileStatus, ReviewFile, Side } from "./types";

type Entry = { state: "pending"; promise: Promise<FileContent> } | { state: "ready"; value: FileContent };

/**
 * The last file contents fetched, least recently used first out. Keys carry the blob id, so a new commit
 * misses by itself; content without a blob id is never cached.
 */
export class ContentCache {
  private readonly entries = new Map<string, Entry>();

  constructor(
    private readonly fetch: (reviewId: string, path: string, side: Side, force: boolean, blob?: string) => Promise<FileContent>,
    readonly capacity = 20,
  ) {}

  static key = (reviewId: string, path: string, side: Side, blob: string) => `${reviewId}|${path}|${side}|${blob}`;

  /** The content when it is already here, without a request. */
  peek(reviewId: string, path: string, side: Side, blob: string | null): FileContent | undefined {
    if (blob === null) return undefined;
    const entry = this.touch(ContentCache.key(reviewId, path, side, blob));
    return entry?.state === "ready" ? entry.value : undefined;
  }

  /** The content from the cache or the server; `force` loads a large file and replaces what was cached. */
  get(reviewId: string, path: string, side: Side, blob: string | null, force = false): Promise<FileContent> {
    if (blob === null) return this.fetch(reviewId, path, side, force);
    const key = ContentCache.key(reviewId, path, side, blob);
    const entry = force ? undefined : this.touch(key);
    if (entry) return entry.state === "ready" ? Promise.resolve(entry.value) : entry.promise;

    const promise = this.fetch(reviewId, path, side, force, blob).then(
      (value) => {
        if (this.entries.get(key)?.state === "pending") this.set(key, { state: "ready", value });
        return value;
      },
      (error: unknown) => {
        this.entries.delete(key);
        throw error;
      },
    );
    this.set(key, { state: "pending", promise });
    return promise;
  }

  has(reviewId: string, path: string, side: Side, blob: string | null): boolean {
    return blob !== null && this.entries.has(ContentCache.key(reviewId, path, side, blob));
  }

  clear(): void {
    this.entries.clear();
  }

  private touch(key: string): Entry | undefined {
    const entry = this.entries.get(key);
    if (entry) {
      this.entries.delete(key);
      this.entries.set(key, entry);
    }
    return entry;
  }

  private set(key: string, entry: Entry): void {
    this.entries.delete(key);
    this.entries.set(key, entry);
    while (this.entries.size > this.capacity) this.entries.delete(this.entries.keys().next().value!);
  }
}

export interface ContentRequest {
  side: Side;
  blob: string | null;
}

/** The sides a file shows: no base for an added or unchanged file, no head for a deleted one. */
export function contentRequests(status: FileStatus | null, baseBlob: string | null, headBlob: string | null): ContentRequest[] {
  const requests: ContentRequest[] = [];
  if (status !== null && status !== "added") requests.push({ side: "base", blob: baseBlob });
  if (status !== "deleted") requests.push({ side: "head", blob: headBlob });
  return requests;
}

export const contentCache = new ContentCache((reviewId, path, side, force, blob) => api.getContent(reviewId, path, side, force, blob));

/** Loads a changed file into the cache ahead of time; failures are left for opening the file to report. */
export function prefetchFile(reviewId: string, change: ReviewFile, cache: ContentCache = contentCache): void {
  if (change.binary) return;
  for (const request of contentRequests(change.status, change.baseBlob, change.headBlob)) {
    if (request.blob !== null) cache.get(reviewId, change.path, request.side, request.blob).catch(() => undefined);
  }
}

/** Runs `work` when the browser is idle, or after 200 ms where idle callbacks are missing; returns a cancel. */
export function whenIdle(work: () => void): () => void {
  if (typeof window.requestIdleCallback === "function") {
    const handle = window.requestIdleCallback(work);
    return () => window.cancelIdleCallback(handle);
  }
  const handle = window.setTimeout(work, 200);
  return () => window.clearTimeout(handle);
}
