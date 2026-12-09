// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { AzureDevOpsStatus, PullRequestLink, Review } from "../api/types";
import { describeActivity, initialAgentState } from "../comments/agentActivity";
import { Header } from "./Header";

const pullRequest: PullRequestLink = {
  id: 111709,
  title: "Cleanup: Remove the Application project",
  url: "https://dev.azure.com/org/project/pullrequest/111709",
  isDraft: false,
  iteration: 3,
  sourceCommit: "640c063a",
  matchesHead: true,
};

const ok: AzureDevOpsStatus = { state: "ok", message: null, fetchedAt: new Date(Date.now() - 2 * 60_000).toISOString(), loading: false };

const review = (overrides: Partial<Review>): Review => ({
  id: "abc",
  repoName: "app",
  repoRoot: "C:/dev/app",
  branch: "feature/x",
  base: "main",
  baseRef: "origin/main",
  mergeBase: "9f3c2a1",
  head: "47be001",
  baseStale: false,
  uncommittedCount: 0,
  draftCount: 0,
  finished: null,
  closed: false,
  agentWaiting: false,
  pullRequest: null,
  files: [],
  ...overrides,
});

afterEach(cleanup);

function renderHeader(overrides: Partial<Review>) {
  render(
    <Header
      theme="system"
      onThemeChange={() => {}}
      onQuickStart={() => {}}
      review={review(overrides)}
      drafts={0}
      activity={describeActivity(false, initialAgentState(false))}
      readOnly={false}
      onSend={vi.fn()}
      onFinish={vi.fn()}
      onReopen={vi.fn()}
      onModeChange={vi.fn().mockResolvedValue(undefined)}
      onOpenFolder={vi.fn().mockResolvedValue(undefined)}
    />,
  );
}

describe("the pull request in the header", () => {
  it("links to the pull request in a new tab with its id and title", () => {
    renderHeader({ pullRequest, azureDevOps: ok });

    const link = screen.getByRole("link", { name: /PR 111709/ }) as HTMLAnchorElement;
    expect(link.href).toBe(pullRequest.url);
    expect(link.target).toBe("_blank");
    expect(link.title).toBe(pullRequest.title);
    expect(link.textContent).toContain(pullRequest.title);
    expect(screen.queryByText("Draft")).toBeNull();
  });

  it("marks an open pull request as Open", () => {
    renderHeader({ pullRequest, azureDevOps: ok });

    expect(screen.getByText("Open").className).toContain("pr-state-open");
  });

  it("marks a draft pull request", () => {
    renderHeader({ pullRequest: { ...pullRequest, isDraft: true }, azureDevOps: ok });

    expect(screen.getByText("Draft").className).toContain("pr-state-draft");
  });

  it("says No PR and shows no link without a pull request", () => {
    renderHeader({ azureDevOps: { ...ok, state: "no-pull-request" } });

    expect(screen.getByText("No PR")).toBeTruthy();
    expect(screen.queryByRole("link")).toBeNull();
  });

  it("leaves the refresh to the Pull Request tab", () => {
    renderHeader({ pullRequest, azureDevOps: ok });

    expect(screen.queryByRole("button", { name: /PR comments/ })).toBeNull();
  });
});
