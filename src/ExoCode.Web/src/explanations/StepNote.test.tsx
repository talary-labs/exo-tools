// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { useEffect } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ExplanationStep } from "../api/types";
import { CommentsProvider, unsavedFiles, useCommentsState } from "../comments/CommentsContext";
import { LineExtras } from "../comments/ThreadView";
import { CodeView } from "../review/CodeView";
import { StepsProvider, type PlacedStep } from "./explanations";

const api = vi.hoisted(() => ({ replyToStep: vi.fn() }));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));

const step = (overrides: Partial<ExplanationStep> = {}): ExplanationStep => ({
  index: 1,
  file: "src/a.cs",
  side: "head",
  startLine: 40,
  endLine: 52,
  note: "Retries happen **here**.",
  code: "old code",
  changed: false,
  threadId: null,
  ...overrides,
});

const placed = (overrides: Partial<ExplanationStep> = {}): PlacedStep => ({ explanationId: "x_1", title: "How retries work", step: step(overrides) });

let unsaved: Set<string> = new Set();

function Harness({ steps, readOnly = false, refreshExplanations = async () => {} }: { steps: PlacedStep[]; readOnly?: boolean; refreshExplanations?: () => Promise<void> }) {
  const comments = useCommentsState({ reviewId: "abc", readOnly, refresh: async () => {}, refreshExplanations, onError: () => {}, onClosed: () => {} });
  unsaved = unsavedFiles(comments, [], steps);
  return (
    <CommentsProvider value={comments}>
      <LineExtras data={{ threads: [], newComments: [], steps }} />
    </CommentsProvider>
  );
}

beforeEach(() => {
  window.sessionStorage.clear();
  api.replyToStep.mockReset().mockResolvedValue({});
});

afterEach(cleanup);

describe("a step note under its lines", () => {
  it("shows the note marked as from the agent with the explanation's title", () => {
    render(<Harness steps={[placed()]} />);

    const note = screen.getByRole("region", { name: "Agent explanation: How retries work" });
    expect(within(note).getByText("Agent")).toBeTruthy();
    expect(within(note).getByText("How retries work")).toBeTruthy();
    expect(within(note).getByText("here").tagName).toBe("STRONG");
    expect(within(note).queryByText("Lines changed")).toBeNull();
  });

  it("starts a thread from a reply, and refetches the explanations", async () => {
    const refreshExplanations = vi.fn(async () => {});
    render(<Harness steps={[placed()]} refreshExplanations={refreshExplanations} />);
    const note = screen.getByRole("region", { name: "Agent explanation: How retries work" });

    fireEvent.click(within(note).getByRole("button", { name: "Reply" }));
    fireEvent.change(within(note).getByLabelText("Reply to the explanation"), { target: { value: "Why three times?" } });
    expect([...unsaved]).toEqual(["src/a.cs"]);
    await act(async () => fireEvent.click(within(note).getByRole("button", { name: "Save draft reply" })));

    expect(api.replyToStep).toHaveBeenCalledWith("abc", "x_1", 1, "Why three times?");
    expect(refreshExplanations).toHaveBeenCalled();
    expect(within(note).queryByLabelText("Reply to the explanation")).toBeNull();
  });

  it("says the lines changed, shows the old code and offers no reply", () => {
    render(<Harness steps={[placed({ changed: true })]} />);

    const note = screen.getByRole("region", { name: "Agent explanation: How retries work" });
    expect(within(note).getByText("Lines changed")).toBeTruthy();
    expect(within(note).getByText("old code").closest("details")?.open).toBe(false);
    expect(within(note).queryByRole("button", { name: "Reply" })).toBeNull();
  });

  it("offers no reply on a closed review", () => {
    render(<Harness steps={[placed()]} readOnly />);

    expect(screen.queryByRole("button", { name: "Reply" })).toBeNull();
  });
});

function CodeHarness({ steps }: { steps: PlacedStep[] }) {
  const comments = useCommentsState({ reviewId: "abc", readOnly: false, refresh: async () => {}, onError: () => {}, onClosed: () => {} });
  return (
    <CommentsProvider value={comments}>
      <StepsProvider value={steps}>
        <CodeView path="src/a.cs" code={"one\ntwo\nthree\n"} placed={new Map()} highlights={[]} />
      </StepsProvider>
    </CommentsProvider>
  );
}

it("shows a step of the open file under its last line in the code view", () => {
  render(<CodeHarness steps={[placed({ startLine: 1, endLine: 2 }), placed({ file: "src/b.cs", note: "Elsewhere." })]} />);

  const note = screen.getByRole("region", { name: "Agent explanation: How retries work" });
  expect(note.closest("tr")?.previousElementSibling?.getAttribute("data-line")).toBe("2");
  expect(screen.queryByText("Elsewhere.")).toBeNull();
});

function SelectedCodeHarness() {
  const comments = useCommentsState({ reviewId: "abc", readOnly: false, refresh: async () => {}, onError: () => {}, onClosed: () => {} });
  const start = comments.startComment;
  useEffect(() => start({ path: "src/a.cs", side: "head", startLine: 2, endLine: 2 }), [start]);
  return (
    <CommentsProvider value={comments}>
      <CodeView path="src/a.cs" code={"one\ntwo\nthree\n"} placed={new Map()} highlights={[]} pointer={{ side: "head", startLine: 1, endLine: 3 }} />
    </CommentsProvider>
  );
}

it("draws the lines being commented on over the lines the agent pointed at", () => {
  render(<SelectedCodeHarness />);

  const rules = [...document.querySelectorAll(".code > style")].map((style) => style.textContent ?? "");
  const pointer = rules.findIndex((rule) => rule.includes("--pointer-highlight"));
  const selected = rules.findIndex((rule) => rule.includes('data-line="2"') && rule.includes("--line-highlight"));
  expect(pointer).toBeGreaterThanOrEqual(0);
  expect(selected).toBeGreaterThan(pointer);
});
