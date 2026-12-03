// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Commit, CommitList, Review, ReviewFile, Thread } from "../api/types";
import { testThread } from "../comments/testThreads";
import { commitAge, CommitsPane, newCommits, threadsForCommit } from "./CommitsPane";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  setViewed: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  refreshAzureDevOps: vi.fn(),
  getExplanations: vi.fn(),
  getCommits: vi.fn(),
  getCommitFiles: vi.fn(),
  seeCommits: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./FilePane", () => ({
  FilePane: ({ path }: { path: string }) => <div data-testid="file-pane">{path}</div>,
}));
vi.mock("./AllChangesPane", () => ({
  AllChangesPane: ({ files, threads, readOnly }: { files: ReviewFile[]; threads: Thread[]; readOnly: boolean }) => (
    <div data-testid="commit-files">
      {files.map((f) => f.path).join(",")} | {threads.length} threads | {readOnly ? "read only" : "editable"}
    </div>
  ),
}));

class FakeEventSource {
  static last: FakeEventSource | null = null;
  constructor(readonly url: string) {
    FakeEventSource.last = this;
  }
  addEventListener() {}
  close() {}
}

const file = (path: string, headBlob: string): ReviewFile => ({
  path,
  oldPath: null,
  status: "modified",
  binary: false,
  large: false,
  baseBlob: "base",
  headBlob,
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
});

const commit = (sha: string, subject: string, fileCount = 1): Commit => ({
  sha,
  subject,
  author: "Claude",
  authoredAt: new Date(Date.now() - 5 * 60_000).toISOString(),
  fileCount,
});

const list = (overrides: Partial<CommitList> = {}): CommitList => ({
  commits: [commit("c3c3c3c3c3", "Third"), commit("b2b2b2b2b2", "Second", 2), commit("a1a1a1a1a1", "First")],
  uncommittedFiles: 0,
  seen: null,
  ...overrides,
});

const review = (overrides: Partial<Review> = {}): Review => ({
  id: "abc",
  repoName: "app",
  repoRoot: "C:/dev/app",
  branch: "feature/x",
  base: "main",
  baseRef: "origin/main",
  mergeBase: "9f3c2a1",
  head: "c3c3c3c3c3",
  baseStale: false,
  uncommittedCount: 0,
  draftCount: 0,
  finished: null,
  closed: false,
  agentWaiting: false,
  pullRequest: null,
  files: [file("src/a.cs", "h")],
  ...overrides,
});

beforeEach(() => {
  vi.stubGlobal("EventSource", FakeEventSource);
  Element.prototype.scrollIntoView = () => {};
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getExplanations.mockResolvedValue({ explanations: [] });
  api.getCommits.mockResolvedValue(list());
  api.getCommitFiles.mockResolvedValue([file("src/a.cs", "h")]);
  api.seeCommits.mockResolvedValue(undefined);
  window.history.replaceState(null, "", "/reviews/abc");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const pane = (props: Partial<Parameters<typeof CommitsPane>[0]> = {}) => (
  <CommitsPane
    reviewId="abc"
    head="c3c3c3c3c3"
    version={null}
    reviewFiles={[file("src/a.cs", "h")]}
    threads={[]}
    layout="split"
    scheme="light"
    refreshToken={0}
    commit={null}
    onCommitChange={() => undefined}
    onLayoutChange={() => undefined}
    onError={() => undefined}
    {...props}
  />
);

describe("commit helpers", () => {
  it("says how long ago a commit was made", () => {
    const now = Date.parse("2026-10-29T12:00:00Z");
    expect(commitAge("2026-10-29T11:59:40Z", now)).toBe("just now");
    expect(commitAge("2026-10-29T11:55:00Z", now)).toBe("5 min ago");
    expect(commitAge("2026-10-29T09:00:00Z", now)).toBe("3 h ago");
    expect(commitAge("2026-10-28T09:00:00Z", now)).toBe("yesterday");
    expect(commitAge("2026-10-25T09:00:00Z", now)).toBe("4 days ago");
  });

  it("marks the commits above the one seen last as new, none the first time, all after a rebase", () => {
    const commits = list().commits;
    expect([...newCommits(commits, "a1a1a1a1a1")]).toEqual(["c3c3c3c3c3", "b2b2b2b2b2"]);
    expect(newCommits(commits, null).size).toBe(0);
    expect(newCommits(commits, "gone").size).toBe(3);
  });

  it("keeps a file's threads only when the commit's version is the review's version", () => {
    const threads = [testThread("src/a.cs", "head", 3), testThread("src/b.cs", "head", 3), testThread("src/a.cs", "base", 2)];
    const reviewFiles = [file("src/a.cs", "same"), file("src/b.cs", "newer")];

    const kept = threadsForCommit([file("src/a.cs", "same"), file("src/b.cs", "older")], reviewFiles, threads);

    expect(kept.map((t) => [t.file, t.side])).toEqual([["src/a.cs", "head"]]);
  });
});

describe("Commits tab", () => {
  it("lists the commits newest first with their id, author, age and file count", async () => {
    render(pane());

    const rows = await screen.findAllByRole("button", { name: /c3c3c3c|b2b2b2b|a1a1a1a/ });
    expect(rows.map((r) => r.querySelector(".commit-subject")!.textContent)).toEqual(["Third", "Second", "First"]);
    expect(rows[1]!.textContent).toContain("Claude · 5 min ago");
    expect(rows[1]!.textContent).toContain("2 files");
  });

  it("shows the uncommitted changes as the first row", async () => {
    api.getCommits.mockResolvedValue(list({ uncommittedFiles: 2 }));
    const choose = vi.fn();
    render(pane({ onCommitChange: choose }));

    const first = (await screen.findByText("Not committed")).closest("button")!;
    expect(first.textContent).toContain("2 files");
    fireEvent.click(first);
    expect(choose).toHaveBeenCalledWith("uncommitted");
  });

  it("marks commits made since the developer last looked and saves the newest as seen", async () => {
    api.getCommits.mockResolvedValue(list({ seen: "a1a1a1a1a1" }));
    render(pane());

    await screen.findByText("Third");
    expect(screen.getAllByText("New")).toHaveLength(2);
    await waitFor(() => expect(api.seeCommits).toHaveBeenCalledWith("abc", "c3c3c3c3c3"));
  });

  it("keeps the marks when the list loads again after the save", async () => {
    api.getCommits.mockResolvedValue(list({ seen: "a1a1a1a1a1" }));
    const { rerender } = render(pane());
    await screen.findByText("Third");

    api.getCommits.mockResolvedValue(list({ seen: "c3c3c3c3c3", commits: [commit("d4d4d4d4d4", "Fourth"), ...list().commits] }));
    rerender(pane({ head: "d4d4d4d4d4" }));

    await screen.findByText("Fourth");
    expect(screen.getAllByText("New")).toHaveLength(3);
  });

  it("shows one commit's files read only, with a way back", async () => {
    const choose = vi.fn();
    render(pane({ commit: "b2b2b2b2b2", onCommitChange: choose, threads: [testThread("src/a.cs", "head", 3)] }));

    expect((await screen.findByTestId("commit-files")).textContent).toBe("src/a.cs | 1 threads | read only");
    expect(api.getCommitFiles).toHaveBeenCalledWith("abc", "b2b2b2b2b2");
    expect(screen.getByText("Second")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "← All commits" }));
    expect(choose).toHaveBeenCalledWith(null);
  });
});

describe("a short commit id", () => {
  it("opens as the full commit it names", async () => {
    const choose = vi.fn();
    render(pane({ commit: "b2b2b2b", onCommitChange: choose }));

    await waitFor(() => expect(choose).toHaveBeenCalledWith("b2b2b2b2b2"));
  });
});

describe("Commits tab on the review page", () => {
  it("sits after Whole Repo and keeps the tab and commit in the address", async () => {
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("file-pane");

    const tabs = [...document.querySelectorAll(".tabs .tab")].map((t) => t.textContent ?? "");
    expect(tabs.findIndex((t) => t.startsWith("Commits"))).toBe(tabs.findIndex((t) => t.startsWith("Whole Repo")) + 1);

    await act(async () => fireEvent.click(screen.getByRole("button", { name: /^Commits/ })));
    fireEvent.click(await screen.findByText("Second"));

    await screen.findByTestId("commit-files");
    expect(window.location.search).toContain("tab=commits");
    expect(window.location.search).toContain("commit=b2b2b2b2b2");
  });

  it("opens on the chosen commit after a reload", async () => {
    window.history.replaceState(null, "", "/reviews/abc?tab=commits&commit=a1a1a1a1a1");

    render(<ReviewPage reviewId="abc" />);

    await screen.findByTestId("commit-files");
    expect(api.getCommitFiles).toHaveBeenCalledWith("abc", "a1a1a1a1a1");
  });
});
