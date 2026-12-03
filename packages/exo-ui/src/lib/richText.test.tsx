// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { CodeLinksProvider, RichText, type CodeLinker } from "./RichText";

afterEach(cleanup);

describe("rich text", () => {
  it("links inline code the tool knows, and opens it in the page", () => {
    const open = vi.fn();
    const linker: CodeLinker = (code) => (code === "3052d6e" ? { href: "?tab=commits&commit=3052d6e", title: "Show commit 3052d6e", open } : null);

    render(
      <CodeLinksProvider value={linker}>
        <RichText text={"Done in `3052d6e`. See `TryParse` too."} />
      </CodeLinksProvider>,
    );
    fireEvent.click(screen.getByRole("link", { name: "3052d6e" }));

    expect(open).toHaveBeenCalled();
    expect(screen.getAllByRole("link")).toHaveLength(1);
  });

  it("leaves inline code as code without a linker", () => {
    render(<RichText text={"Done in `3052d6e`."} />);

    expect(screen.queryByRole("link")).toBeNull();
  });
});
