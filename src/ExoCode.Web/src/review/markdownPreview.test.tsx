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

  it("lets the developer comment on a piece of the preview, on the lines it comes from", async () => {
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");
    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    expect(screen.getByRole("button", { name: "Comment on line 1" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Comment on line 3" }));

    expect(screen.getByText("New comment on branch line 3")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "head title" })).toBeTruthy();
  });

  it("gives each heading, paragraph, list item, code block and table row its own lines", async () => {
    const content = [
      "# Title",
      "",
      "A paragraph on",
      "two lines.",
      "",
      "- Outer item",
      "  - Inner item",
      "",
      "```",
      "code",
      "```",
      "",
      "| A | B |",
      "| - | - |",
      "| 1 | 2 |",
    ].join("\n");
    api.getContent.mockImplementation((_: string, path: string, side: Side) =>
      Promise.resolve({ path, side, binary: false, large: false, size: 10, content: side === "head" ? content : "# Old" }),
    );
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");
    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    const labels = screen.getAllByRole("button", { name: /^Comment on / }).map((button) => button.getAttribute("aria-label"));

    expect(labels).toEqual([
      "Comment on line 1",
      "Comment on lines 3-4",
      "Comment on line 6",
      "Comment on line 7",
      "Comment on lines 9-11",
      "Comment on line 13",
      "Comment on line 15",
    ]);
  });

  const previewOf = async (content: string) => {
    api.getContent.mockImplementation((_: string, path: string, side: Side) =>
      Promise.resolve({ path, side, binary: false, large: false, size: 10, content: side === "head" ? content : "# Old" }),
    );
    window.history.replaceState(null, "", "/reviews/abc?file=docs%2Fguide.md");
    render(<ReviewPage reviewId="abc" />);
    await screen.findByTestId("diff");
    fireEvent.click(screen.getByRole("button", { name: "Preview" }));
    return screen.getAllByRole("button", { name: /^Comment on / }).map((button) => button.getAttribute("aria-label"));
  };

  it("keeps a footnote on the lines it was written on", async () => {
    const labels = await previewOf("Text[^1]\n\n[^1]: Note.\n\nMore text.\n");

    expect(labels).toEqual(["Comment on line 1", "Comment on line 5", "Comment on line 3"]);
  });

  it("still takes a comment on a file with nothing to draw", async () => {
    const labels = await previewOf("<div>\nhi\n</div>\n");

    expect(labels).toEqual(["Comment on line 1"]);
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
