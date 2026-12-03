import { describe, expect, it } from "vitest";
import { seedAdoThreads } from "./adoFixtures";
import { MockThreads, type MockError } from "./mockThreads";

const store = () =>
  new MockThreads({
    head: () => "head1",
    mergeBase: "base1",
    text: (path, side) => (path === "a.cs" ? (side === "head" ? "one\ntwo\nthree\n" : "one\n") : undefined),
  });

const draft = (s: MockThreads, line = 2) => s.create({ file: "a.cs", side: "head", startLine: line, endLine: line, body: "Fix" });

describe("mock threads", () => {
  it("anchors a new thread on the commit of its side with the code", () => {
    const s = store();

    const thread = s.create({ file: "a.cs", side: "head", startLine: 2, endLine: 3, body: "Fix" });

    expect(thread.anchor).toMatchObject({ commit: "head1", code: "two\nthree" });
    expect(thread.comments[0]?.state).toBe("draft");
  });

  it("carries the agent note a new thread replies to on its first comment", () => {
    const s = store();

    const thread = s.create({ file: "a.cs", side: "head", startLine: 2, endLine: 2, body: "Why?" }, { source: "agent-note", author: "Agent", body: "Retries" });

    expect(thread.comments[0]?.replyTo).toEqual({ source: "agent-note", author: "Agent", body: "Retries" });
  });

  it("rejects invalid input with the contract's codes", () => {
    const s = store();

    const codeOf = (action: () => unknown) => {
      try {
        action();
        return null;
      } catch (error) {
        return (error as MockError).code;
      }
    };

    expect(codeOf(() => s.create({ file: "b.cs", side: "head", startLine: 1, endLine: 1, body: "x" }))).toBe("invalid-file");
    expect(codeOf(() => s.create({ file: "a.cs", side: "base", startLine: 2, endLine: 2, body: "x" }))).toBe("invalid-lines");
    expect(codeOf(() => s.create({ file: "a.cs", side: "head", startLine: 1, endLine: 1, body: " " }))).toBe("invalid-body");
  });

  it("deletes the thread with its last draft", () => {
    const s = store();
    const thread = draft(s);

    s.remove(thread.comments[0]!.id);

    expect(s.threads).toEqual([]);
  });

  it("sends every draft in one batch and refuses an empty send", () => {
    const s = store();
    draft(s, 1);
    draft(s, 2);

    expect(s.send()).toEqual({ batchId: "b_0001", commentCount: 2 });
    expect(s.draftCount).toBe(0);
    expect(() => s.send()).toThrow("no-drafts");
  });

  it("refuses to change sent comments and to resolve draft-only threads", () => {
    const s = store();
    const thread = draft(s);
    expect(() => s.setResolved(thread.id, true)).toThrow("thread-has-only-drafts");

    s.send();

    expect(() => s.edit(thread.comments[0]!.id, "x")).toThrow("not-a-draft");
    s.setResolved(thread.id, true);
    expect(thread.resolved).toBe(true);
  });

  it("clears the finish when a new batch is sent", () => {
    const s = store();
    s.finish();
    draft(s);

    s.send();

    expect(s.finished).toBeNull();
  });

  it("withdraws a finish the agent has not received when reopened", () => {
    const s = store();
    s.finish();

    s.reopen();

    expect(s.finished).toBeNull();
    expect(s.deliver()).toBeNull();
  });

  it("hands each batch to the agent once and replies as the agent", () => {
    const s = store();
    const thread = draft(s);
    s.send();

    expect(s.deliver()?.id).toBe("b_0001");
    expect(s.deliver()).toBeNull();
    expect(s.agentReply(null, "Done", true)?.id).toBe(thread.id);
    expect(thread.comments.at(-1)?.author.kind).toBe("agent");
    expect(thread.resolved).toBe(true);
  });

  it("refuses writes once closed", () => {
    const s = store();
    s.closed = true;

    expect(() => draft(s)).toThrow("review-closed");
  });

  it("keeps Azure DevOps comments read-only but takes local replies and resolves", () => {
    const s = store();
    const [thread] = (s.threads = seedAdoThreads("head1", "base1"));

    expect(() => s.edit(thread!.comments[0]!.id, "x")).toThrow("not-a-draft");
    expect(() => s.remove(thread!.comments[0]!.id)).toThrow("not-a-draft");
    s.setResolved(thread!.id, true);
    expect(s.reply(thread!.id, "Agent, please do this").state).toBe("draft");
    expect(thread!.resolved).toBe(true);
  });

  it("seeds every Azure DevOps status, a bot, a pull request-level and an outdated thread", () => {
    const threads = seedAdoThreads("head1", "base1");

    expect(new Set(threads.map((t) => t.adoStatus))).toEqual(new Set(["active", "fixed", "pending", "wontFix", "closed", "byDesign"]));
    expect(threads.some((t) => t.comments.some((c) => c.author.isBot))).toBe(true);
    expect(threads.some((t) => t.file === null && t.overview)).toBe(true);
    expect(threads.some((t) => t.outdated && t.overview)).toBe(true);
  });
});
