export function formatSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export const shortSha = (sha: string) => sha.slice(0, 7);

export const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`;
