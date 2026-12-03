// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { AdoStatus, Thread } from "../api/types";
import { CommentsProvider, useCommentsState } from "./CommentsContext";
import { testAdoThread, testComment } from "./testThreads";
import { ThreadView } from "./ThreadView";

const api = vi.hoisted(() => ({
  createThread: vi.fn(),
  reply: vi.fn(),
  editComment: vi.fn(),
  deleteComment: vi.fn(),
  setResolved: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));

function Harness({ threads }: { threads: Thread[] }) {
  const comments = useCommentsState({ reviewId: "abc", readOnly: false, refresh: async () => {}, onError: () => {}, onClosed: () => {} });
  return (
    <CommentsProvider value={comments}>
      {threads.map((t) => (
        <ThreadView key={t.id} thread={t} />
      ))}
    </CommentsProvider>
  );
}

beforeEach(() => {
  for (const fn of Object.values(api)) fn.mockReset().mockResolvedValue(undefined);
});

afterEach(cleanup);

describe("an Azure DevOps thread", () => {
  it("shows the Azure DevOps badge and the author's name", () => {
    render(<Harness threads={[testAdoThread("src/a.cs", { line: 3, author: "Alex Reviewer" })]} />);

    expect(screen.getAllByText("Azure DevOps").length).toBeGreaterThan(0);
    expect(screen.getByText(/Alex Reviewer/)).toBeTruthy();
    expect(screen.queryByText("Bot")).toBeNull();
  });

  it("marks a bot comment with a bot badge", () => {
    render(<Harness threads={[testAdoThread("src/a.cs", { line: 3, author: "Project Collection Build Service (contoso)", isBot: true })]} />);

    expect(screen.getByText(/Project Collection Build Service/)).toBeTruthy();
    expect(screen.getByText("Bot")).toBeTruthy();
  });

  it.each<[AdoStatus, string, boolean]>([
    ["active", "Active", false],
    ["pending", "Pending", false],
    ["fixed", "Fixed", true],
    ["wontFix", "Won't fix", true],
    ["closed", "Closed", true],
    ["byDesign", "By design", true],
    ["unknown", "Unknown", false],
  ])("shows status %s as %s, folded: %s", (status, label, folded) => {
    const { container } = render(<Harness threads={[testAdoThread("src/a.cs", { line: 3, status })]} />);

    expect(screen.getByText(label)).toBeTruthy();
    expect(container.querySelector(".thread-folded") !== null).toBe(folded);
  });

  it("unfolds a closed thread on click and folds it again", () => {
    const { container } = render(<Harness threads={[testAdoThread("src/a.cs", { line: 3, status: "fixed" })]} />);

    fireEvent.click(container.querySelector(".thread-folded")!);
    expect(screen.getByText("Name this after what it checks")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Fold" }));
    expect(container.querySelector(".thread-folded")).not.toBeNull();
  });

  it("links to the discussion in Azure DevOps in a new tab", () => {
    const thread = testAdoThread("src/a.cs", { line: 3, id: 1015017 });
    render(<Harness threads={[thread]} />);

    const link = screen.getByRole("link", { name: /Open in Azure DevOps/ }) as HTMLAnchorElement;
    expect(link.href).toBe(thread.url);
    expect(link.target).toBe("_blank");
  });

  it("never offers to edit or delete Azure DevOps comments", () => {
    render(<Harness threads={[testAdoThread("src/a.cs", { line: 3 })]} />);

    expect(screen.queryByRole("button", { name: "Edit" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Delete" })).toBeNull();
  });

  it("says that a reply goes to the agent, and saves it as a draft", async () => {
    const thread = testAdoThread("src/a.cs", { line: 3 });
    render(<Harness threads={[thread]} />);

    fireEvent.click(screen.getByRole("button", { name: "Reply" }));
    expect(screen.getByText("Replies go to the agent, not to Azure DevOps.")).toBeTruthy();
    fireEvent.change(screen.getByLabelText("Reply"), { target: { value: "Agent, please do this" } });
    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Save draft reply" })));

    expect(api.reply).toHaveBeenCalledWith("abc", thread.id, "Agent, please do this");
  });

  it("lets the developer edit their own draft reply", () => {
    const thread = testAdoThread("src/a.cs", { line: 3 });
    thread.comments.push(testComment({ state: "draft", body: "Agent, please do this" }));
    render(<Harness threads={[thread]} />);

    expect(screen.getAllByRole("button", { name: "Edit" })).toHaveLength(1);
  });

  it("resolves locally without a sent comment and keeps showing its status", async () => {
    const thread = testAdoThread("src/a.cs", { line: 3 });
    const { rerender } = render(<Harness threads={[thread]} />);

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Resolve" })));
    expect(api.setResolved).toHaveBeenCalledWith("abc", thread.id, true);

    rerender(<Harness threads={[{ ...thread, resolved: true }]} />);
    expect(screen.getByText("Resolved")).toBeTruthy();
    expect(screen.getByText("Active")).toBeTruthy();
  });

  it("shows the server's notice", () => {
    const thread = { ...testAdoThread("src/a.cs", { line: 3, outdated: true }), notice: "No longer in the pull request" };
    render(<Harness threads={[thread]} />);

    expect(screen.getByText("No longer in the pull request")).toBeTruthy();
  });
});
