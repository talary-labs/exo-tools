import type { ExoComment, ExoThread } from "../conversation/types";

let next = 0;

export function comment(over: Partial<ExoComment> = {}): ExoComment {
  next++;
  const at = over.createdAt ?? `2026-10-26T10:${String(next).padStart(2, "0")}:00Z`;
  return { id: `c${next}`, author: { kind: "developer", name: "Dev" }, body: "Hello", state: "sent", createdAt: at, updatedAt: at, ...over };
}

export const agent = (over: Partial<ExoComment> = {}) => comment({ author: { kind: "agent", name: "Claude" }, ...over });

export function thread(comments: ExoComment[], over: Partial<ExoThread> = {}): ExoThread {
  next++;
  return { id: `t${next}`, resolved: false, comments, ...over };
}
