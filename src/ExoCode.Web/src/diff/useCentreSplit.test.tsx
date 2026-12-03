// @vitest-environment jsdom
import { cleanup, fireEvent, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { loadSplitPercent, prefsCookie } from "../lib/prefs";
import { splitPercentVar, useCentreSplit } from "./useCentreSplit";

function Harness() {
  const split = useCentreSplit();
  return (
    <div data-testid="holder" {...split}>
      <div className="split-diff-view-normal" data-testid="view">
        <div className="old-diff-table-wrapper" />
        <div className="diff-split-line" data-testid="line" />
        <div className="new-diff-table-wrapper" data-testid="new" />
      </div>
    </div>
  );
}

function renderSplit() {
  const result = render(<Harness />);
  const view = result.getByTestId("view");
  view.getBoundingClientRect = () => ({ left: 100, width: 1000, top: 0, height: 10, right: 1100, bottom: 10, x: 100, y: 0, toJSON: () => ({}) });
  return { holder: result.getByTestId("holder"), line: result.getByTestId("line"), other: result.getByTestId("new") };
}

const share = (holder: HTMLElement) => holder.style.getPropertyValue(splitPercentVar);

beforeEach(() => {
  document.cookie = `${prefsCookie}=; Max-Age=0; Path=/`;
});

afterEach(cleanup);

describe("the centre split of the side by side diff", () => {
  it("follows a drag of the centre line and remembers where it ended", () => {
    const { holder, line } = renderSplit();
    expect(share(holder)).toBe("50%");

    fireEvent.pointerDown(line, { button: 0, clientX: 600, pointerId: 1 });
    fireEvent.pointerMove(line, { clientX: 400, pointerId: 1 });
    fireEvent.pointerUp(line, { pointerId: 1 });

    expect(share(holder)).toBe("30%");
    expect(loadSplitPercent()).toBe(30);
  });

  it("keeps each side at least a fifth of the width", () => {
    const { holder, line } = renderSplit();

    fireEvent.pointerDown(line, { button: 0, clientX: 600, pointerId: 1 });
    fireEvent.pointerMove(line, { clientX: 0, pointerId: 1 });
    expect(share(holder)).toBe("20%");

    fireEvent.pointerMove(line, { clientX: 5000, pointerId: 1 });
    expect(share(holder)).toBe("80%");
  });

  it("does not move when a drag starts on the code", () => {
    const { holder, other } = renderSplit();

    fireEvent.pointerDown(other, { button: 0, clientX: 600, pointerId: 1 });
    fireEvent.pointerMove(other, { clientX: 300, pointerId: 1 });

    expect(share(holder)).toBe("50%");
  });

  it("centres again on a double-click of the line", () => {
    document.cookie = `${prefsCookie}=${encodeURIComponent(JSON.stringify({ splitPercent: 35 }))}; Path=/`;
    const { holder, line } = renderSplit();
    expect(share(holder)).toBe("35%");

    fireEvent.doubleClick(line);

    expect(share(holder)).toBe("50%");
    expect(loadSplitPercent()).toBe(50);
  });
});
