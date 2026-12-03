// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { useState } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Explanation, ExplanationStep, Thread } from "../api/types";
import { CommentsProvider, useCommentsState } from "../comments/CommentsContext";
import { conversationOf } from "../comments/conversation";
import { testComment, testThread } from "../comments/testThreads";
import { ConversationPane } from "./ConversationPane";

const api = vi.hoisted(() => ({ replyToStep: vi.fn(), dismissThread: vi.fn() }));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));

const step = (overrides: Partial<ExplanationStep> = {}): ExplanationStep => ({
  index: 1,
  file: "src/a.cs",
  side: "head",
  startLine: 40,
  endLine: 52,
  note: "Retries happen here.",
  code: "retry(3);",
  changed: false,
  threadId: null,
  ...overrides,
});

const explanation = (steps: ExplanationStep[]): Explanation => ({
  id: "x_1",
  title: "How retries work",
  summary: "Retries in one place.",
  createdAt: "2026-10-21T10:00:00Z",
  steps,
});

function Harness({ explanations, threads = [], readOnly = false }: { explanations: Explanation[]; threads?: Thread[]; readOnly?: boolean }) {
  const comments = useCommentsState({ reviewId: "abc", readOnly, refresh: async () => {}, onError: () => {}, onClosed: () => {} });
  const [showDismissed, setShowDismissed] = useState(false);
  return (
    <CommentsProvider value={comments}>
      <ConversationPane
        conversation={conversationOf(threads, showDismissed)}
        showDismissed={showDismissed}
        onShowDismissedChange={setShowDismissed}
        threads={threads}
        explanations={explanations}
        focusedExplanation={null}
        onFocused={() => {}}
        readOnly={readOnly}
        onSend={async () => {}}
        onPickThread={() => {}}
        onPickStep={() => {}}
        onDismiss={async () => {}}
      />
    </CommentsProvider>
  );
}

const stepsList = () => screen.getByRole("list", { name: "Steps of How retries work" });

beforeEach(() => {
  window.sessionStorage.clear();
  api.replyToStep.mockReset().mockResolvedValue({});
  api.dismissThread.mockReset().mockResolvedValue(undefined);
});

afterEach(cleanup);

describe("a step on the explanation card", () => {
  it("offers Reply beside its file and lines, and saves the reply as a draft thread on the step", async () => {
    render(<Harness explanations={[explanation([step()])]} />);
    const location = stepsList().querySelector(".item-location")!;

    fireEvent.click(within(location as HTMLElement).getByRole("button", { name: "Reply" }));
    fireEvent.change(within(stepsList()).getByLabelText("Reply to the explanation"), { target: { value: "Why three times?" } });
    await act(async () => fireEvent.click(within(stepsList()).getByRole("button", { name: "Save draft reply" })));

    expect(api.replyToStep).toHaveBeenCalledWith("abc", "x_1", 1, "Why three times?");
  });

  it("shows the developer's reply under the step, in place of the Reply button", () => {
    const thread = testThread("src/a.cs", "head", 40, 52, { id: "t_step" });
    thread.comments = [
      testComment({ state: "draft", body: "Why three times?", replyTo: { source: "agent-note", author: "Claude", body: "Retries happen here." } }),
    ];
    render(<Harness explanations={[explanation([step({ threadId: "t_step" })])]} threads={[thread]} />);

    expect(within(stepsList()).getByText("Why three times?")).toBeTruthy();
    expect(within(stepsList()).queryByRole("button", { name: "Reply" })).toBeNull();
  });

  it("offers no reply on lines that changed or on a closed review", () => {
    render(<Harness explanations={[explanation([step({ changed: true })])]} />);
    expect(within(stepsList()).queryByRole("button", { name: "Reply" })).toBeNull();
    cleanup();

    render(<Harness explanations={[explanation([step()])]} readOnly />);
    expect(within(stepsList()).queryByRole("button", { name: "Reply" })).toBeNull();
  });
});

describe("the Explanations section", () => {
  it("lists a reply to a step under Drafts too, and offers Send to agent at its top", () => {
    const thread = testThread("src/a.cs", "head", 40, 52, { id: "t_step" });
    thread.comments = [testComment({ state: "draft", body: "Why three times?" })];
    render(<Harness explanations={[explanation([step({ threadId: "t_step" })])]} threads={[thread]} />);

    const drafts = screen.getByRole("list", { name: "Drafts" });
    expect(within(drafts).getByText("Why three times?")).toBeTruthy();
    const section = screen.getByRole("region", { name: "Explanations" });
    expect(within(section.querySelector(".tab-section-head") as HTMLElement).getByRole("button", { name: "Send to agent (1)" })).toBeTruthy();
  });

  it("offers no Send to agent at its top when there are no drafts", () => {
    render(<Harness explanations={[explanation([step()])]} />);

    expect(screen.queryByRole("button", { name: /Send to agent/ })).toBeNull();
  });
});

describe("the Done section", () => {
  const doneThread = (id: string, line: number): Thread => {
    const thread = testThread("src/a.cs", "head", line, line, { id, resolved: true });
    thread.comments = [...thread.comments, testComment({ author: { kind: "agent", name: "Claude" }, body: "Fixed." })];
    return thread;
  };
  const doneList = () => screen.getByRole("list", { name: "Done" });

  it("dismisses one thread from its item", async () => {
    render(<Harness explanations={[]} threads={[doneThread("t_1", 1), doneThread("t_2", 2)]} />);

    const first = within(doneList()).getAllByRole("listitem")[0]!;
    await act(async () => fireEvent.click(within(first).getByRole("button", { name: /^Dismiss the thread/ })));

    expect(api.dismissThread).toHaveBeenCalledTimes(1);
    expect(api.dismissThread).toHaveBeenCalledWith("abc", "t_2");
  });

  it("dismisses every thread with Dismiss all", async () => {
    render(<Harness explanations={[]} threads={[doneThread("t_1", 1), doneThread("t_2", 2)]} />);

    const section = screen.getByRole("region", { name: "Done" });
    await act(async () => fireEvent.click(within(section).getByRole("button", { name: "Dismiss all" })));

    expect(api.dismissThread.mock.calls).toEqual([
      ["abc", "t_2"],
      ["abc", "t_1"],
    ]);
  });

  it("offers no Dismiss on a closed review", () => {
    render(<Harness explanations={[]} threads={[doneThread("t_1", 1)]} readOnly />);

    const section = screen.getByRole("region", { name: "Done" });
    expect(within(section).queryByRole("button", { name: "Dismiss all" })).toBeNull();
    expect(within(doneList()).queryByRole("button", { name: /^Dismiss the thread/ })).toBeNull();
  });

  it("offers one Dismiss per item, not a second one on the thread inside it", () => {
    render(<Harness explanations={[]} threads={[doneThread("t_1", 1)]} />);

    expect(within(doneList()).queryByRole("button", { name: "Dismiss" })).toBeNull();
  });

  it("shows dismissed threads, marked Dismissed and without Dismiss, while Show dismissed is on", () => {
    const dismissed = { ...doneThread("t_1", 1), dismissed: true };
    render(<Harness explanations={[]} threads={[dismissed]} />);
    expect(screen.queryByRole("list", { name: "Done" })).toBeNull();

    fireEvent.click(screen.getByRole("checkbox", { name: "Show dismissed (1)" }));

    const item = within(doneList()).getByRole("listitem");
    expect(within(item).getAllByText("Dismissed").length).toBeGreaterThan(0);
    expect(within(item).queryByRole("button", { name: /^Dismiss/ })).toBeNull();
  });
});
