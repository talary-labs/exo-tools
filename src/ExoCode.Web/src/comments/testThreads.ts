import type { AdoStatus, CommentState, Side, Thread, ThreadComment } from "../api/types";

let sequence = 0;

export function testComment(overrides: Partial<ThreadComment> = {}): ThreadComment {
  sequence++;
  const at = `2026-10-15T10:${String(sequence % 60).padStart(2, "0")}:00Z`;
  return {
    id: `c_${sequence}`,
    author: { kind: "developer", name: "You" },
    body: "Use a guard clause.",
    state: "sent",
    commit: "47be001c",
    createdAt: at,
    updatedAt: at,
    ...overrides,
  };
}

export function testThread(
  file: string,
  side: Side,
  startLine: number,
  endLine = startLine,
  options: { resolved?: boolean; outdated?: boolean; states?: CommentState[]; id?: string } = {},
): Thread {
  sequence++;
  const outdated = options.outdated ?? false;
  return {
    id: options.id ?? `t_${sequence}`,
    source: "exocode",
    file,
    side,
    startLine: outdated ? null : startLine,
    endLine: outdated ? null : endLine,
    anchor: { commit: "47be001c", file, startLine, endLine, code: "code" },
    outdated,
    resolved: options.resolved ?? false,
    comments: (options.states ?? ["sent"]).map((state) => testComment({ state })),
  };
}

export function testAdoThread(
  file: string | null,
  options: { status?: AdoStatus; line?: number; outdated?: boolean; isBot?: boolean; author?: string; id?: number } = {},
): Thread {
  sequence++;
  const id = options.id ?? 1000 + sequence;
  const line = file === null ? null : (options.line ?? null);
  const outdated = options.outdated ?? false;
  return {
    id: `ado_${id}`,
    source: "azure-devops",
    adoThreadId: id,
    adoStatus: options.status ?? "active",
    url: `https://dev.azure.com/org/project/pullrequest/7?discussionId=${id}`,
    file,
    side: line === null ? null : "head",
    startLine: outdated ? null : line,
    endLine: outdated ? null : line,
    anchor: line === null ? null : { commit: "47be001c", file: file!, startLine: line, endLine: line, code: "code" },
    outdated,
    overview: file === null || line === null || outdated,
    notice: null,
    resolved: false,
    comments: [
      testComment({
        id: `ado_${id}_1`,
        author: { kind: "azure-devops", name: options.author ?? "Alex Reviewer", isBot: options.isBot ?? false },
        body: "Name this after what it checks",
        state: "published",
        commit: null,
      }),
    ],
  };
}
