import { describe, expect, it } from "vitest";
import type { Thread } from "../api/types";
import { conversationOf, hasConversation, shownThreads } from "./conversation";
import { testAdoThread, testComment, testThread } from "./testThreads";

const withAgentReply = (thread: Thread): Thread => ({
  ...thread,
  comments: [...thread.comments, testComment({ author: { kind: "agent", name: "Agent" }, body: "Done." })],
});

describe("the conversation", () => {
  it("lists every draft, in file and line order", () => {
    const b = testThread("src/b.cs", "head", 1, 1, { states: ["draft"] });
    const a = testThread("src/a.cs", "head", 9, 9, { states: ["sent", "draft"] });

    const { drafts } = conversationOf([b, a]);

    expect(drafts.map((d) => d.thread.file)).toEqual(["src/a.cs", "src/b.cs"]);
    expect(drafts[0]!.comment).toBe(a.comments[1]);
  });

  it("puts the thread the agent replied in last at the top of Done", () => {
    const early = { ...withAgentReply(testThread("src/a.cs", "head", 1, 1)), resolved: true };
    const late = { ...withAgentReply(testThread("src/z.cs", "head", 1, 1)), resolved: true };

    const { done } = conversationOf([early, late]);

    expect(done.map((d) => d.thread.file)).toEqual(["src/z.cs", "src/a.cs"]);
  });

  it("waits for the developer only while the agent spoke last on an open thread", () => {
    const answered = withAgentReply(testThread("src/a.cs", "head", 1));
    const repliedAgain = { ...answered, comments: [...answered.comments, testComment({ state: "draft" })] };
    const resolved = { ...withAgentReply(testThread("src/a.cs", "head", 2)), resolved: true };
    const resolvedWithoutAgent = testThread("src/a.cs", "head", 3, 3, { resolved: true });

    const { waiting, done } = conversationOf([answered, repliedAgain, resolved, resolvedWithoutAgent]);

    expect(waiting.map((w) => w.thread)).toEqual([answered]);
    expect(done.map((d) => d.thread)).toEqual([resolved]);
  });

  it("lists an Azure DevOps thread closed there under Done, though ExoCode did not resolve it", () => {
    const closed = { ...withAgentReply(testAdoThread("src/a.cs", { status: "closed", line: 1 })), resolved: false };
    const active = withAgentReply(testAdoThread("src/a.cs", { status: "active", line: 2 }));

    const { waiting, done } = conversationOf([closed, active]);

    expect(done.map((d) => d.thread)).toEqual([closed]);
    expect(waiting.map((w) => w.thread)).toEqual([active]);
  });

  it("leaves a dismissed thread out of Done", () => {
    const resolved = { ...withAgentReply(testThread("src/a.cs", "head", 1)), resolved: true };
    const dismissed = { ...resolved, id: "t_dismissed", dismissed: true };

    expect(conversationOf([resolved, dismissed]).done.map((d) => d.thread)).toEqual([resolved]);
  });

  it("lists and counts dismissed threads under Done when the developer shows them", () => {
    const resolved = { ...withAgentReply(testThread("src/a.cs", "head", 1)), resolved: true };
    const dismissed = { ...resolved, id: "t_dismissed", dismissed: true };

    expect(conversationOf([resolved, dismissed]).dismissedCount).toBe(1);
    expect(conversationOf([resolved, dismissed], true).done.map((d) => d.thread.id)).toEqual([resolved.id, dismissed.id]);
  });

  it("keeps dismissed threads out of the code views unless shown", () => {
    const open = testThread("src/a.cs", "head", 1);
    const dismissed = { ...testThread("src/a.cs", "head", 2, 2, { resolved: true }), dismissed: true };

    expect(shownThreads([open, dismissed], false)).toEqual([open]);
    expect(shownThreads([open, dismissed], true)).toEqual([open, dismissed]);
  });

  it("is with the agent while the developer's sent comment is last on an open thread", () => {
    const sent = testThread("src/a.cs", "head", 1, 1, { states: ["sent"] });
    const answered = withAgentReply(testThread("src/a.cs", "head", 2, 2, { states: ["sent"] }));
    const resolved = testThread("src/a.cs", "head", 3, 3, { states: ["sent"], resolved: true });

    expect(conversationOf([sent, answered, resolved]).sent.map((s) => s.thread)).toEqual([sent]);
  });

  it("has a conversation when a thread holds a draft, a sent comment or an agent reply", () => {
    expect(hasConversation([testAdoThread("src/a.cs", { line: 1 })])).toBe(false);
    expect(hasConversation([testThread("src/a.cs", "head", 1, 1, { states: ["draft"] })])).toBe(true);
    expect(hasConversation([testThread("src/a.cs", "head", 1, 1, { states: ["sent"] })])).toBe(true);
    expect(hasConversation([withAgentReply(testThread("src/a.cs", "head", 1))])).toBe(true);
  });
});
