// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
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

const file = (path: string, overrides: Partial<ReviewFile> = {}): ReviewFile => ({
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
  ...overrides,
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
  files: [
    file("img/logo.svg"),
    file("img/photo.png", { binary: true }),
    file("img/new.png", { binary: true, status: "added", baseBlob: null }),
    file("bin/tool.dll", { binary: true }),
  ],
});

const open = async (path: string) => {
  window.history.replaceState(null, "", `/reviews/abc?file=${encodeURIComponent(path)}`);
  render(<ReviewPage reviewId="abc" />);
  await screen.findAllByText(path);
};

const imageSources = () => screen.queryAllByRole("img").filter((img) => img.tagName === "IMG").map((img) => img.getAttribute("src"));

beforeEach(() => {
  contentCache.clear();
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }));
  Element.prototype.scrollIntoView = () => {};
  for (const fn of Object.values(api)) fn.mockReset();
  api.getReview.mockResolvedValue(review());
  api.getThreads.mockResolvedValue({ threads: [] });
  api.getContent.mockImplementation((_: string, path: string, side: Side) =>
    Promise.resolve({ path, side, binary: false, large: false, size: 10, content: `<svg><!-- ${side} --></svg>\n` }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("an image file", () => {
  it("shows a changed image before and after, from each side's version", async () => {
    await open("img/photo.png");

    expect(screen.getByText("Before")).toBeTruthy();
    expect(screen.getByText("After")).toBeTruthy();
    expect(imageSources()).toEqual([
      "/api/reviews/abc/image?path=img%2Fphoto.png&side=base&blob=b-img%2Fphoto.png",
      "/api/reviews/abc/image?path=img%2Fphoto.png&side=head&blob=h-img%2Fphoto.png",
    ]);
    expect(screen.queryByText("Binary file not shown.")).toBeNull();
  });

  it("shows only the new picture of an added image", async () => {
    await open("img/new.png");

    expect(screen.getByText("Added")).toBeTruthy();
    expect(imageSources()).toHaveLength(1);
  });

  it("still says other binary files are not shown", async () => {
    await open("bin/tool.dll");

    expect(await screen.findByText("Binary file not shown.")).toBeTruthy();
    expect(imageSources()).toEqual([]);
  });
});

describe("an SVG file", () => {
  it("shows its lines first, and the pictures with Preview", async () => {
    await open("img/logo.svg");
    await screen.findByTestId("diff");
    expect(imageSources()).toEqual([]);

    fireEvent.click(screen.getByRole("button", { name: "Preview" }));

    expect(screen.queryByTestId("diff")).toBeNull();
    expect(imageSources()).toHaveLength(2);
  });
});
