// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Thread } from "../api/types";
import { CommentsProvider, useCommentsState, type PendingComment } from "./CommentsContext";
import { testComment, testThread } from "./testThreads";
import { LineExtras, ListedThreads, ThreadView } from "./ThreadView";

const api = vi.hoisted(() => ({
  createThread: vi.fn(),
  reply: vi.fn(),
  editComment: vi.fn(),
  deleteComment: vi.fn(),
  setResolved: vi.fn(),
  dismissThread: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));

interface HarnessProps {
  threads: Thread[];
  readOnly?: boolean;
  pending?: PendingComment;
  refresh?: () => Promise<void>;
  onClosed?: () => void;
}

let startPending: ((p: PendingComment) => void) | null = null;

function Harness({ threads, readOnly = false, refresh = async () => {}, onClosed = () => {}, pending }: HarnessProps) {
  const comments = useCommentsState({ reviewId: "abc", readOnly, refresh, onError: () => {}, onClosed });
  startPending = comments.startComment;
  return (
    <CommentsProvider value={comments}>
      {threads.map((t) => (
        <ThreadView key={t.id} thread={t} />
      ))}
      {pending && <LineExtras data={{ threads: [], newComments: comments.pendings.filter((p) => p.path === pending.path), steps: [] }} />}
    </CommentsProvider>
  );
}

beforeEach(() => {
  for (const fn of Object.values(api)) fn.mockReset().mockResolvedValue(undefined);
});

afterEach(cleanup);

describe("Dismiss on a thread with the code", () => {
  it("dismisses a resolved thread from its header", async () => {
    render(<Harness threads={[testThread("src/a.cs", "head", 1, 1, { id: "t_done", resolved: true })]} />);

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Dismiss" })));

    expect(api.dismissThread).toHaveBeenCalledWith("abc", "t_done");
  });

  it("is not offered on an open thread, a dismissed thread or a closed review", () => {
    render(<Harness threads={[testThread("src/a.cs", "head", 1)]} />);
    expect(screen.queryByRole("button", { name: "Dismiss" })).toBeNull();
    cleanup();

    render(<Harness threads={[{ ...testThread("src/a.cs", "head", 1, 1, { resolved: true }), dismissed: true }]} />);
    expect(screen.queryByRole("button", { name: "Dismiss" })).toBeNull();
    expect(screen.getByText("Dismissed")).toBeTruthy();
    cleanup();

    render(<Harness threads={[testThread("src/a.cs", "head", 1, 1, { resolved: true })]} readOnly />);
    expect(screen.queryByRole("button", { name: "Dismiss" })).toBeNull();
  });
});

describe("a thread", () => {
  it("shows who wrote each comment", () => {
    const thread = testThread("src/a.cs", "head", 1);
    thread.comments = [
      testComment({ body: "Why?" }),
      testComment({ author: { kind: "agent", name: "Agent" }, body: "Because." }),
      testComment({ author: { kind: "azure-devops", name: "Jane Doe" }, body: "Agreed." }),
    ];

    render(<Harness threads={[thread]} />);

    expect(screen.getByText("You")).toBeTruthy();
    expect(screen.getByText("Agent")).toBeTruthy();
    expect(screen.getByText("Azure DevOps")).toBeTruthy();
    expect(screen.getByText(/Jane Doe/)).toBeTruthy();
  });

  it("renders bodies as Markdown without raw HTML", () => {
    const thread = testThread("src/a.cs", "head", 1);
    thread.comments = [testComment({ body: "Use **guard** <b>clauses</b>" })];

    const { container } = render(<Harness threads={[thread]} />);

    expect(container.querySelector(".comment-body strong")?.textContent).toBe("guard");
    expect(container.querySelector(".comment-body b")).toBeNull();
  });

  it("quotes the agent note a reply answers", () => {
    const thread = testThread("src/a.cs", "head", 1);
    thread.comments = [testComment({ body: "Why three times?", replyTo: { source: "agent-note", author: "Agent", body: "Retries happen here" } })];

    render(<Harness threads={[thread]} />);

    expect(screen.getByText("Reply to agent note")).toBeTruthy();
    expect(screen.getByText("Retries happen here").closest("blockquote")).toBeTruthy();
    expect(screen.getByText("Why three times?")).toBeTruthy();
  });

  it("marks drafts and lets them be edited and deleted, unlike sent comments", () => {
    const thread = testThread("src/a.cs", "head", 1, 1, { states: ["sent", "draft"] });

    const { container } = render(<Harness threads={[thread]} />);

    const [sent, draft] = [...container.querySelectorAll(".comment")];
    expect(sent!.classList.contains("draft")).toBe(false);
    expect(draft!.classList.contains("draft")).toBe(true);
    expect(screen.getAllByRole("button", { name: "Edit" })).toHaveLength(1);
    expect(screen.getAllByRole("button", { name: "Delete" })).toHaveLength(1);
  });

  it("saves an edited draft", async () => {
    const thread = testThread("src/a.cs", "head", 1, 1, { states: ["draft"] });

    render(<Harness threads={[thread]} />);
    fireEvent.click(screen.getByRole("button", { name: "Edit" }));
    fireEvent.change(screen.getByLabelText("Edit draft"), { target: { value: "Better text" } });
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Save" })));

    expect(api.editComment).toHaveBeenCalledWith("abc", thread.comments[0]!.id, "Better text");
    expect(screen.queryByLabelText("Edit draft")).toBeNull();
  });

  it("asks in the page before deleting a draft", async () => {
    const thread = testThread("src/a.cs", "head", 1, 1, { states: ["draft"] });

    render(<Harness threads={[thread]} />);
    fireEvent.click(screen.getByRole("button", { name: "Delete" }));
    expect(api.deleteComment).not.toHaveBeenCalled();
    await act(async () => fireEvent.click(screen.getByRole("group", { name: "Confirm delete" }).querySelector("button")!));

    expect(api.deleteComment).toHaveBeenCalledWith("abc", thread.comments[0]!.id);
  });

  it("has no Reply or Resolve while it holds only drafts", () => {
    render(<Harness threads={[testThread("src/a.cs", "head", 1, 1, { states: ["draft"] })]} />);

    expect(screen.queryByRole("button", { name: "Reply" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Resolve" })).toBeNull();
    expect(screen.getByRole("button", { name: "Edit" })).toBeTruthy();
  });

  it("resolves a thread with a sent comment", async () => {
    const thread = testThread("src/a.cs", "head", 1);

    render(<Harness threads={[thread]} />);
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Resolve" })));

    expect(api.setResolved).toHaveBeenCalledWith("abc", thread.id, true);
  });

  it("folds a resolved thread to one line and expands it on click", () => {
    const thread = testThread("src/a.cs", "head", 1, 1, { resolved: true });
    thread.comments = [testComment({ body: "Rename this method." })];

    render(<Harness threads={[thread]} />);
    expect(screen.getByText("Rename this method.").closest(".thread-folded")).toBeTruthy();
    expect(screen.getByText("Resolved")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reopen" })).toBeNull();

    fireEvent.click(screen.getByText("Rename this method."));

    expect(screen.getByRole("button", { name: "Reopen" })).toBeTruthy();
  });

  it("adds a reply as a draft and keeps the typed text across a refetch", async () => {
    const thread = testThread("src/a.cs", "head", 1);

    const { rerender } = render(<Harness threads={[thread]} />);
    fireEvent.click(screen.getByRole("button", { name: "Reply" }));
    fireEvent.change(screen.getByLabelText("Reply"), { target: { value: "Half typed" } });
    rerender(<Harness threads={[{ ...thread, comments: [...thread.comments, testComment({ author: { kind: "agent", name: "Agent" } })] }]} />);

    expect((screen.getByLabelText("Reply") as HTMLTextAreaElement).value).toBe("Half typed");

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Save draft reply" })));
    expect(api.reply).toHaveBeenCalledWith("abc", thread.id, "Half typed");
  });

  it("disables the controls of a closed review but keeps the thread readable", () => {
    render(<Harness threads={[testThread("src/a.cs", "head", 1, 1, { states: ["draft"] })]} readOnly />);

    expect(screen.getByText("Use a guard clause.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reply" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Edit" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Resolve" })).toBeNull();
  });

  it("reports a closed review when a write is refused", async () => {
    const { ApiError } = await import("../api/client");
    api.setResolved.mockRejectedValue(new ApiError(409, "closed", "review-closed"));
    const onClosed = vi.fn();

    render(<Harness threads={[testThread("src/a.cs", "head", 1)]} onClosed={onClosed} />);
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Resolve" })));

    expect(onClosed).toHaveBeenCalled();
  });
});

describe("a new comment", () => {
  const pending: PendingComment = { path: "src/a.cs", side: "head", startLine: 40, endLine: 45 };

  it("does not save without text", () => {
    render(<Harness threads={[]} pending={pending} />);
    act(() => startPending!(pending));

    expect((screen.getByRole("button", { name: "Save draft" }) as HTMLButtonElement).disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("New comment"), { target: { value: "   " } });
    expect((screen.getByRole("button", { name: "Save draft" }) as HTMLButtonElement).disabled).toBe(true);
  });

  it("saves a draft on the selected range", async () => {
    render(<Harness threads={[]} pending={pending} />);
    act(() => startPending!(pending));
    expect(screen.getByText("New comment on branch lines 40-45")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("New comment"), { target: { value: "Use a guard clause." } });
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Save draft" })));

    expect(api.createThread).toHaveBeenCalledWith("abc", {
      file: "src/a.cs",
      side: "head",
      startLine: 40,
      endLine: 45,
      body: "Use a guard clause.",
    });
    expect(screen.queryByLabelText("New comment")).toBeNull();
  });

  it("keeps nothing when cancelled", () => {
    render(<Harness threads={[]} pending={pending} />);
    act(() => startPending!(pending));
    fireEvent.change(screen.getByLabelText("New comment"), { target: { value: "Never mind" } });

    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(screen.queryByLabelText("New comment")).toBeNull();
    expect(api.createThread).not.toHaveBeenCalled();
  });

  it.each([
    ["Ctrl+Enter", { ctrlKey: true }],
    ["Cmd+Enter", { metaKey: true }],
  ])("saves with %s without the page seeing the key", async (_, modifier) => {
    const pageKeys = vi.fn();
    window.addEventListener("keydown", pageKeys);
    render(<Harness threads={[]} pending={pending} />);
    act(() => startPending!(pending));
    fireEvent.change(screen.getByLabelText("New comment"), { target: { value: "Use a guard clause." } });

    await act(async () => fireEvent.keyDown(screen.getByLabelText("New comment"), { key: "Enter", ...modifier }));

    window.removeEventListener("keydown", pageKeys);
    expect(api.createThread).toHaveBeenCalled();
    expect(pageKeys).not.toHaveBeenCalled();
  });

  it("cancels with Esc without saving", () => {
    const pageKeys = vi.fn();
    window.addEventListener("keydown", pageKeys);
    render(<Harness threads={[]} pending={pending} />);
    act(() => startPending!(pending));
    fireEvent.change(screen.getByLabelText("New comment"), { target: { value: "Never mind" } });

    fireEvent.keyDown(screen.getByLabelText("New comment"), { key: "Escape" });

    window.removeEventListener("keydown", pageKeys);
    expect(screen.queryByLabelText("New comment")).toBeNull();
    expect(api.createThread).not.toHaveBeenCalled();
    expect(pageKeys).not.toHaveBeenCalled();
  });

  it("does not save on a plain Enter", () => {
    render(<Harness threads={[]} pending={pending} />);
    act(() => startPending!(pending));
    fireEvent.change(screen.getByLabelText("New comment"), { target: { value: "Line one" } });

    fireEvent.keyDown(screen.getByLabelText("New comment"), { key: "Enter" });

    expect(api.createThread).not.toHaveBeenCalled();
  });
});

describe("threads not on a current line", () => {
  it("lists an outdated thread with the code it was written on", () => {
    const thread = testThread("src/a.cs", "head", 40, 42, { outdated: true });
    thread.anchor!.code = "if (order is null)";

    function List() {
      const comments = useCommentsState({ reviewId: "abc", readOnly: false, refresh: async () => {}, onError: () => {}, onClosed: () => {} });
      return (
        <CommentsProvider value={comments}>
          <ListedThreads threads={[thread]} />
        </CommentsProvider>
      );
    }
    render(<List />);

    expect(screen.getByText("Outdated")).toBeTruthy();
    expect(screen.getByText("if (order is null)")).toBeTruthy();
    expect(screen.getByText(/lines 40-42/)).toBeTruthy();
  });
});

describe("folding", () => {
  it("folds an open thread to one row and opens it again", () => {
    const thread = testThread("src/a.cs", "head", 3);
    thread.comments = [testComment({ body: "Use a guard clause." })];
    render(<Harness threads={[thread]} />);

    fireEvent.click(screen.getByRole("button", { name: "Fold" }));

    expect(screen.queryByRole("button", { name: "Reply" })).toBeNull();
    fireEvent.click(screen.getByTitle("Show the thread"));
    expect(screen.getByRole("button", { name: "Reply" })).toBeTruthy();
  });
});
