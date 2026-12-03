// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { minSidebarWidth, Splitter } from "./Splitter";

afterEach(cleanup);

function renderSplitter(width = 320) {
  const onResize = vi.fn();
  const onCommit = vi.fn();
  const onReset = vi.fn();
  render(<Splitter width={width} onResize={onResize} onCommit={onCommit} onReset={onReset} />);
  return { onResize, onCommit, onReset, splitter: screen.getByRole("separator", { name: "Resize the file list" }) };
}

describe("splitter", () => {
  it("follows a drag and remembers the width when it ends", () => {
    const { onResize, onCommit, splitter } = renderSplitter();

    fireEvent.pointerDown(splitter, { button: 0, clientX: 320, pointerId: 1 });
    fireEvent.pointerMove(splitter, { clientX: 400, pointerId: 1 });
    fireEvent.pointerUp(splitter, { pointerId: 1 });

    expect(onResize).toHaveBeenLastCalledWith(400);
    expect(onCommit).toHaveBeenCalledExactlyOnceWith(400);
  });

  it("keeps the width within its limits", () => {
    const { onResize, splitter } = renderSplitter();

    fireEvent.pointerDown(splitter, { button: 0, clientX: 320, pointerId: 1 });
    fireEvent.pointerMove(splitter, { clientX: -500, pointerId: 1 });
    expect(onResize).toHaveBeenLastCalledWith(minSidebarWidth);

    fireEvent.pointerMove(splitter, { clientX: 100000, pointerId: 1 });
    expect(onResize).toHaveBeenLastCalledWith(Math.round(window.innerWidth * 0.7));
  });

  it("does not remember a click without a move", () => {
    const { onCommit, splitter } = renderSplitter();

    fireEvent.pointerDown(splitter, { button: 0, clientX: 320, pointerId: 1 });
    fireEvent.pointerUp(splitter, { pointerId: 1 });

    expect(onCommit).not.toHaveBeenCalled();
  });

  it("resizes with the arrow keys and resets on double-click", () => {
    const { onCommit, onReset, splitter } = renderSplitter();

    fireEvent.keyDown(splitter, { key: "ArrowRight" });
    expect(onCommit).toHaveBeenLastCalledWith(336);
    fireEvent.keyDown(splitter, { key: "ArrowLeft" });
    expect(onCommit).toHaveBeenLastCalledWith(304);

    fireEvent.doubleClick(splitter);
    expect(onReset).toHaveBeenCalledOnce();
  });
});
