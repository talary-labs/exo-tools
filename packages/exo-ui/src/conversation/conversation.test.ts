import { describe, expect, it } from "vitest";
import { agent, comment, thread } from "../test/threads";
import { conversationOf, draftCount } from "./conversation";
import { deliveryOf } from "./delivery";
import { threadButtonInfo } from "./ThreadButton";

describe("conversationOf", () => {
  it("sorts threads into drafts, with the agent, waiting for you and done", () => {
    const draft = thread([comment({ state: "draft" })]);
    const sent = thread([comment()]);
    const answered = thread([comment(), agent()]);
    const done = thread([comment(), agent()], { resolved: true });
    const doneWithoutAgent = thread([comment()], { resolved: true });

    const result = conversationOf([draft, sent, answered, done, doneWithoutAgent]);

    expect(result.drafts.map((item) => item.thread.id)).toEqual([draft.id]);
    expect(result.sent.map((item) => item.thread.id)).toEqual([sent.id]);
    expect(result.waiting.map((item) => item.thread.id)).toEqual([answered.id]);
    expect(result.done.map((item) => item.thread.id)).toEqual([done.id]);
  });

  it("puts the newest activity first", () => {
    const older = thread([comment({ createdAt: "2026-10-26T09:00:00Z", updatedAt: "2026-10-26T09:00:00Z" })]);
    const newer = thread([comment({ createdAt: "2026-10-26T11:00:00Z", updatedAt: "2026-10-26T11:00:00Z" })]);

    expect(conversationOf([older, newer]).sent.map((item) => item.thread.id)).toEqual([newer.id, older.id]);
  });

  it("leaves dismissed threads off the done list", () => {
    const dismissed = thread([comment(), agent()], { resolved: true, dismissed: true });

    expect(conversationOf([dismissed]).done).toEqual([]);
  });

  it("counts drafts across threads", () => {
    expect(draftCount([thread([comment({ state: "draft" }), comment({ state: "draft" })]), thread([comment()])])).toBe(2);
  });
});

describe("deliveryOf", () => {
  it("says the agent does not have a sent comment yet", () => {
    expect(deliveryOf(thread([comment({ delivered: false })]))?.text).toBe("Waiting for the agent");
  });

  it("says the agent has a sent comment it took", () => {
    expect(deliveryOf(thread([comment({ delivered: true })]))?.text).toBe("Agent has it");
  });

  it("says nothing when the tool does not track delivery or the agent replied last", () => {
    expect(deliveryOf(thread([comment()]))).toBeNull();
    expect(deliveryOf(thread([comment({ delivered: true }), agent()]))).toBeNull();
  });
});

describe("threadButtonInfo", () => {
  it("offers a new thread when the object has none", () => {
    expect(threadButtonInfo([])).toEqual({ state: "none", count: 0 });
  });

  it("shows the clock while a message waits for the agent", () => {
    expect(threadButtonInfo([thread([comment({ delivered: false })])]).state).toBe("waiting");
  });

  it("marks an agent reply newer than the last look as unread", () => {
    const answered = thread([comment(), agent({ createdAt: "2026-10-26T12:00:00Z" })]);

    expect(threadButtonInfo([answered], "2026-10-26T11:00:00Z")).toEqual({ state: "unread", count: 2 });
    expect(threadButtonInfo([answered], "2026-10-26T13:00:00Z")).toEqual({ state: "threads", count: 2 });
  });
});
