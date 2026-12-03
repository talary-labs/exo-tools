// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { contentCache } from "../api/contentCache";
import type { Review, ReviewFile, Side } from "../api/types";
import { ReviewPage } from "./ReviewPage";

const api = vi.hoisted(() => ({
  getReview: vi.fn(),
  getTree: vi.fn(),
  getThreads: vi.fn(),
  getContent: vi.fn(),
  setViewed: vi.fn(),
  setMode: vi.fn(),
  send: vi.fn(),
  finish: vi.fn(),
  refreshAzureDevOps: vi.fn(),
}));

vi.mock("../api/client", async (original) => ({ ...(await original<typeof import("../api/client")>()), api }));
vi.mock("./DiffPane", () => ({
  DiffPane: ({ newPath }: { newPath: string }) => <div data-testid="diff">{newPath}</div>,
}));

class FakeEventSource {
  addEventListener() {}
  close() {}
}

const file = (path: string): ReviewFile => ({
  path,
  oldPath: null,
  status: "modified",
  binary: false,
  large: false,
  baseBlob: `b-${path}`,
  headBlob: `h-${path}`,
  viewed: false,
  openThreads: 0,
  hasDrafts: false,
  uncommitted: false,
});

const review = (): Review => ({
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
  mode: "committed",
  modeReason: null,
  workingTreeVersion: null,
  files: [file("docs/guide.md"), file("src/a.cs")],
});

beforeEach(() => {
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `# ${side} title\n\nSome **bold** text.` }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("the Markdown preview", () => {
  it("shows the branch side of a Markdown file as rendered text, and the lines again when turned off", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");

    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    expect(screen.getByRole("heading", { name: "head title" })).toBeTruthy();
    expect(screen.getByText("bold").tagName).toBe("STRONG");
    expect(screen.queryByTestId("diff")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    expect(screen.getByTestId("diff")).toBeTruthy();
  });

  it("is not offered for other files", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=src%2Fa.cs");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");

    expect(screen.queryByRole("button", { name: "Preview" })).toBeNull();
  });
});

describe("the Markdown renderer", () => {
  it("renders tables, task lists and strikethrough as Azure DevOps does", async () => {
    api.getContent.mockImplementation((_: string, path: string, side: Side) =>
      Promise.resolve({
        path,
        side,
        binary: false,
        large: false,
        size: 10,
        content: side === "base" ? "" : "| Name | Size |\n| --- | --- |\n| a | 1 |\n\n- [x] done\n- [ ] to do\n\n~~old~~",
      }),
    );
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");

    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    expect(screen.getByRole("table")).toBeTruthy();
    expect(screen.getByRole("columnheader", { name: "Size" })).toBeTruthy();
    const preview = within(document.querySelector<HTMLElement>(".markdown-preview")!);
    expect(preview.getAllByRole("checkbox").map((box) => (box as HTMLInputElement).checked)).toEqual([true, false]);
    expect(screen.getByText("old").tagName).toBe("DEL");
  });
});
