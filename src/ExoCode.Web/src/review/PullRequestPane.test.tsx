// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { act } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { AzureDevOpsStatus, PullRequestLink, Thread } from "../api/types";
import { CommentsProvider, useCommentsState } from "../comments/CommentsContext";
import { testAdoThread } from "../comments/testThreads";
import { PullRequestPane } from "./PullRequestPane";

afterEach(cleanup);

const pullRequest: PullRequestLink = {
  id: 111709,
  title: "Cleanup: Remove the Application project",
  url: "https://dev.azure.com/org/project/_git/repo/pullrequest/111709",
  isDraft: false,
  iteration: 3,
  sourceCommit: null,
  matchesHead: false,
  description: "## Summary\nRemoves the **Application** project.",
  createdBy: "Marc Talary",
};

const ok: AzureDevOpsStatus = { state: "ok", message: null, fetchedAt: new Date(Date.now() - 2 * 60_000).toISOString(), loading: false };

function Harness({
  threads,
  onOpenFile,
  pr = pullRequest,
  status = ok,
  onRefresh = async () => {},
}: {
  threads: Thread[];
  onOpenFile: (path: string) => void;
  pr?: PullRequestLink | null;
  status?: AzureDevOpsStatus;
  onRefresh?: () => Promise<void>;
}) {
  const comments = useCommentsState({ reviewId: "abc", readOnly: false, refresh: async () => {}, onError: () => {}, onClosed: () => {} });
  return (
    <CommentsProvider value={comments}>
      <PullRequestPane threads={threads} pullRequest={pr} azureDevOps={status} onRefresh={onRefresh} onOpenFile={onOpenFile} />
    </CommentsProvider>
  );
}

describe("the Pull Request tab", () => {
  it("shows the description, then the pull request comments with their code", () => {
    const outdated = testAdoThread("src/Foo.cs", { line: 108, outdated: true });
    outdated.anchor!.code = "if (order is null)";

    render(<Harness threads={[testAdoThread(null), testAdoThread("src/Bar.cs"), outdated]} onOpenFile={vi.fn()} />);

    expect(screen.getByRole("heading", { name: "PR Description" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "PR 111709: Cleanup: Remove the Application project" })).toBeTruthy();
    expect(screen.getByText("Opened by Marc Talary")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Summary" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "PR Comments" })).toBeTruthy();
    expect(screen.getByText("Pull request")).toBeTruthy();
    expect(screen.getByText("whole file")).toBeTruthy();
    expect(screen.getByText(/line 108/)).toBeTruthy();
    expect(screen.getByText("if (order is null)")).toBeTruthy();
  });

  it("says when the pull request has no comments off the code", () => {
    render(<Harness threads={[]} onOpenFile={vi.fn()} />);

    expect(screen.getByText("No comments on the pull request.")).toBeTruthy();
  });

  it("refreshes the pull request comments from an icon button and says when they were fetched", async () => {
    const onRefresh = vi.fn().mockResolvedValue(undefined);
    render(<Harness threads={[]} onOpenFile={vi.fn()} onRefresh={onRefresh} />);
    expect(screen.getByText("Updated 2 min ago")).toBeTruthy();

    const button = screen.getByRole("button", { name: "Refresh PR comments" });
    expect(button.textContent).toBe("⟳");
    await act(async () => fireEvent.click(button));

    expect(onRefresh).toHaveBeenCalledOnce();
  });

  it("shows progress while a fetch runs", () => {
    render(<Harness threads={[]} onOpenFile={vi.fn()} status={{ ...ok, loading: true }} />);

    const button = screen.getByRole("button", { name: "Refreshing PR comments" }) as HTMLButtonElement;
    expect(button.disabled).toBe(true);
    expect(button.querySelector(".spinning")).not.toBeNull();
    expect(screen.queryByText(/Updated/)).toBeNull();
  });

  it("opens a thread's file", () => {
    const onOpenFile = vi.fn();
    render(<Harness threads={[testAdoThread("src/Bar.cs")]} onOpenFile={onOpenFile} />);

    fireEvent.click(screen.getByRole("button", { name: "src/Bar.cs" }));

    expect(onOpenFile).toHaveBeenCalledWith("src/Bar.cs");
  });

  it("lists the comments kept from a closed pull request without a description", () => {
    render(<Harness threads={[testAdoThread(null)]} onOpenFile={vi.fn()} pr={null} />);

    expect(screen.queryByRole("heading", { name: "PR Description" })).toBeNull();
    expect(screen.getByRole("heading", { name: "PR Comments" })).toBeTruthy();
    expect(screen.getByText("Pull request")).toBeTruthy();
  });
});
