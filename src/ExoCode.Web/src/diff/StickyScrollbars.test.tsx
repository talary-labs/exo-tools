// @vitest-environment jsdom
import { act, cleanup, fireEvent, render } from "@testing-library/react";
import { useRef } from "react";
import { afterEach, describe, expect, it } from "vitest";
import { StickyScrollbars } from "./StickyScrollbars";

function Diff({ wide }: { wide: boolean }) {
  const tables = useRef<HTMLDivElement>(null);
  return (
    <div>
      <div ref={tables}>
        <div className="old-diff-table-wrapper" data-wide={wide} />
        <div className="new-diff-table-wrapper" data-wide={wide} />
      </div>
      <StickyScrollbars diff={tables} />
    </div>
  );
}

const sizes = (wide: boolean) => {
  Object.defineProperty(HTMLElement.prototype, "clientWidth", { configurable: true, get: () => 400 });
  Object.defineProperty(HTMLElement.prototype, "scrollWidth", {
    configurable: true,
    get(this: HTMLElement) {
      return wide && this.className.includes("diff-table-wrapper") ? 900 : 400;
    },
  });
};

afterEach(() => {
  cleanup();
  delete (HTMLElement.prototype as { clientWidth?: number }).clientWidth;
  delete (HTMLElement.prototype as { scrollWidth?: number }).scrollWidth;
});

describe("the sticky scroll bars", () => {
  it("show a bar for each side when a line is wider than its side", () => {
    sizes(true);
    const { container } = render(<Diff wide />);

    const bars = container.querySelectorAll<HTMLElement>(".diff-scrollbar");
    expect(bars).toHaveLength(2);
    expect((bars[0]!.firstElementChild as HTMLElement).style.width).toBe("900px");
  });

  it("scroll both sides together", () => {
    sizes(true);
    const { container } = render(<Diff wide />);
    const [oldSide, newSide] = [...container.querySelectorAll<HTMLElement>("[class$='diff-table-wrapper']")];
    const bars = container.querySelectorAll<HTMLElement>(".diff-scrollbar");

    act(() => {
      bars[1]!.scrollLeft = 120;
      fireEvent.scroll(bars[1]!);
    });

    expect(oldSide!.scrollLeft).toBe(120);
    expect(newSide!.scrollLeft).toBe(120);
  });

  it("show nothing when every line fits", () => {
    sizes(false);
    const { container } = render(<Diff wide={false} />);

    expect(container.querySelector(".diff-scrollbars")).toBeNull();
  });
});
