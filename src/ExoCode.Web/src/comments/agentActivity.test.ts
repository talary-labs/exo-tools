import { describe, expect, it } from "vitest";
import { describeActivity, initialAgentState, onAgentStatus, onFinished, onBatchSent } from "./agentActivity";

describe("agent activity", () => {
  it("shows that the agent is waiting", () => {
    const state = onAgentStatus(initialAgentState(false), { waiting: true, lastDeliveredBatchId: null });

    expect(describeActivity(false, state)).toBe("waiting");
  });

  it("starts from the waiting flag of the review", () => {
    expect(describeActivity(false, initialAgentState(true))).toBe("waiting");
  });

  it("shows that the agent is working once it took the sent batch", () => {
    let state = onAgentStatus(initialAgentState(false), { waiting: true, lastDeliveredBatchId: null });
    state = onBatchSent(state, "b_0004");
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0004" });

    expect(describeActivity(false, state)).toBe("working");
  });

  it("shows working when the status event arrives before the send response", () => {
    let state = onAgentStatus(initialAgentState(false), { waiting: true, lastDeliveredBatchId: "b_0003" });
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0004" });
    state = onBatchSent(state, "b_0004");

    expect(describeActivity(false, state)).toBe("working");
  });

  it("does not show working when a wait times out without a batch", () => {
    let state = onAgentStatus(initialAgentState(false), { waiting: true, lastDeliveredBatchId: "b_0003" });
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0003" });

    expect(describeActivity(false, state)).toBe("idle");
  });

  it("shows a sent batch the agent has not taken yet", () => {
    const state = onBatchSent(initialAgentState(false), "b_0001");

    expect(describeActivity(false, state)).toBe("sent");
  });

  it("stops working when the agent waits again", () => {
    let state = onBatchSent(initialAgentState(false), "b_0001");
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0001" });
    state = onAgentStatus(state, { waiting: true, lastDeliveredBatchId: "b_0001" });

    expect(describeActivity(false, state)).toBe("waiting");
  });

  it("keeps showing what the agent does after a finish", () => {
    let state = onBatchSent(initialAgentState(true), "b_0001");
    state = onFinished(state);

    expect(describeActivity(false, state)).toBe("waiting");
  });

  it("does not say sent once the agent took a later batch", () => {
    let state = onBatchSent(initialAgentState(false), "b_0002");
    state = onFinished(onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0003" }));

    expect(describeActivity(false, state)).toBe("idle");
  });

  it("does not show working when the agent takes the finish", () => {
    let state = onAgentStatus(initialAgentState(false), { waiting: false, lastDeliveredBatchId: "b_0001" });
    state = onBatchSent(state, "b_0002");
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0002" });
    state = onFinished(state);
    state = onAgentStatus(state, { waiting: true, lastDeliveredBatchId: "b_0002" });
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0003" });

    expect(state.working).toBe(false);
  });

  it("shows working again for a batch sent after the finish", () => {
    let state = onFinished(initialAgentState(false));
    state = onBatchSent(state, "b_0004");
    state = onAgentStatus(state, { waiting: false, lastDeliveredBatchId: "b_0004" });

    expect(describeActivity(false, state)).toBe("working");
  });

  it("shows a closed review above everything else", () => {
    expect(describeActivity(true, initialAgentState(true))).toBe("closed");
  });
});
